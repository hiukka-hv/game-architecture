using System;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Platforms.Unity.Bootstrap.Tests
{
    [Timeout(10000)]
    public sealed class UnityApplicationBootstrapLifecycleTests
    {
        private static readonly MethodInfo AwakeMethod =
            typeof(UnityApplicationBootstrap).GetMethod(
                "Awake",
                BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo DontDestroyOnLoadField =
            typeof(UnityApplicationBootstrap).GetField(
                "dontDestroyOnLoad",
                BindingFlags.Instance | BindingFlags.NonPublic);

        private GameObject _rootObject;

        [TearDown]
        public void TearDown()
        {
            if (_rootObject != null)
            {
                UnityEngine.Object.DestroyImmediate(
                    _rootObject);
                _rootObject = null;
            }
        }

        [Test]
        public void Awake_WhenStartupOwnerIsMissing_RejectsComposition()
        {
            UnityApplicationBootstrap bootstrap =
                CreateBootstrap(
                    0,
                    null);

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(
                    () => InvokeAwake(bootstrap));

            StringAssert.Contains(
                "exactly one",
                exception.Message);
            Assert.That(
                bootstrap.Application,
                Is.Null);
        }

        [Test]
        public void Awake_WhenStartupOwnersAreDuplicated_RejectsComposition()
        {
            UnityApplicationBootstrap bootstrap =
                CreateBootstrap(
                    2,
                    null);

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(
                    () => InvokeAwake(bootstrap));

            StringAssert.Contains(
                "found 2",
                exception.Message);
            Assert.That(
                bootstrap.Application,
                Is.Null);
        }

        [Test]
        public async Task Awake_WhenConsumerInitializationFails_RunsOwnedShutdown()
        {
            TestShutdownHandler shutdownHandler =
                new TestShutdownHandler();
            UnityApplicationBootstrap bootstrap =
                CreateBootstrap(
                    1,
                    shutdownHandler,
                    true);

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(
                    () => InvokeAwake(bootstrap));

            StringAssert.Contains(
                "failed to initialize",
                exception.Message);

            await bootstrap.ShutdownAsync().AsTask();

            Assert.That(shutdownHandler.ShutdownCount, Is.EqualTo(1));
            Assert.That(
                bootstrap.Application,
                Is.Null);
        }

        [Test]
        public async Task Awake_WhenPreStartCleanupBlocks_PreservesOriginalFailureAndOwnership()
        {
            TestShutdownHandler shutdownHandler =
                new TestShutdownHandler(isBlocking: true);
            UnityApplicationBootstrap bootstrap =
                CreateBootstrap(1, shutdownHandler, true);

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(
                    () => InvokeAwake(bootstrap));

            StringAssert.Contains("failed to initialize", exception.Message);
            await shutdownHandler.Entered;
            Assert.That(bootstrap.Application, Is.Not.Null);
            Assert.That(shutdownHandler.ShutdownCount, Is.EqualTo(1));

            shutdownHandler.Complete();
            await bootstrap.ShutdownAsync().AsTask();

            Assert.That(shutdownHandler.ShutdownCount, Is.EqualTo(1));
            Assert.That(bootstrap.Application, Is.Null);
        }

        [Test]
        public async Task Awake_WhenPreStartCleanupIsPending_RetainsApplicationForRetry()
        {
            TestShutdownHandler shutdownHandler =
                new TestShutdownHandler(
                    exception: new InvalidOperationException("pending cleanup"),
                    retryable: true);
            UnityApplicationBootstrap bootstrap =
                CreateBootstrap(1, shutdownHandler, true);

            LogAssert.Expect(
                LogType.Exception,
                new Regex("pending cleanup", RegexOptions.Singleline));

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(
                    () => InvokeAwake(bootstrap));

            StringAssert.Contains("failed to initialize", exception.Message);
            await shutdownHandler.Entered;
            Assert.That(bootstrap.Application, Is.Not.Null);
            Assert.That(shutdownHandler.ShutdownCount, Is.EqualTo(1));

            shutdownHandler.AllowCleanupRetry();
            await bootstrap.ShutdownAsync().AsTask();

            Assert.That(shutdownHandler.ShutdownCount, Is.EqualTo(2));
            Assert.That(bootstrap.Application, Is.Null);
        }

        [Test]
        public async Task WaitForStartupAsync_WhenOwnerCompletes_ReportsReadiness()
        {
            TestShutdownHandler shutdownHandler =
                new TestShutdownHandler();
            UnityApplicationBootstrap bootstrap =
                CreateBootstrap(
                    1,
                    shutdownHandler);
            TestStartupOwner startupOwner =
                _rootObject.GetComponent<TestStartupOwner>();

            InvokeAwake(bootstrap);
            startupOwner.Complete();

            await bootstrap
                .WaitForStartupAsync()
                .AsTask();

            Assert.That(
                startupOwner.StartCount,
                Is.EqualTo(1));

            await bootstrap
                .ShutdownAsync()
                .AsTask();
        }

        [Test]
        public async Task Startup_WhenOwnerFails_CleansUpAndPreservesFailure()
        {
            TestShutdownHandler shutdownHandler =
                new TestShutdownHandler();
            UnityApplicationBootstrap bootstrap =
                CreateBootstrap(
                    1,
                    shutdownHandler);
            TestStartupOwner startupOwner =
                _rootObject.GetComponent<TestStartupOwner>();

            startupOwner.StartupException =
                new InvalidOperationException(
                    "startup failed");

            LogAssert.Expect(
                LogType.Exception,
                new Regex(
                    "startup failed",
                    RegexOptions.Singleline));

            InvokeAwake(bootstrap);

            InvalidOperationException exception = null;

            try
            {
                await bootstrap
                    .WaitForStartupAsync()
                    .AsTask();
            }
            catch (InvalidOperationException caught)
            {
                exception = caught;
            }

            Assert.That(
                exception,
                Is.Not.Null);
            StringAssert.Contains(
                "failed to start",
                exception.Message);

            await bootstrap
                .ShutdownAsync()
                .AsTask();

            Assert.That(
                shutdownHandler.ShutdownCount,
                Is.EqualTo(1));
            Assert.That(
                bootstrap.Application,
                Is.Null);
        }

        [Test]
        public async Task ShutdownAsync_WhenStartupIsActive_CancelsAndCleansUpOnce()
        {
            TestShutdownHandler shutdownHandler =
                new TestShutdownHandler();
            UnityApplicationBootstrap bootstrap =
                CreateBootstrap(
                    1,
                    shutdownHandler);
            TestStartupOwner startupOwner =
                _rootObject.GetComponent<TestStartupOwner>();

            InvokeAwake(bootstrap);

            await UniTask.Yield();

            await bootstrap
                .ShutdownAsync()
                .AsTask();
            await bootstrap
                .ShutdownAsync()
                .AsTask();

            Assert.That(
                startupOwner.CancellationObserved,
                Is.True);
            Assert.That(
                shutdownHandler.ShutdownCount,
                Is.EqualTo(1));
            Assert.That(
                bootstrap.Application,
                Is.Null);
        }

        [Test]
        public async Task ShutdownAsync_WhenCallerCancels_SharedCleanupContinues()
        {
            TestShutdownHandler shutdownHandler =
                new TestShutdownHandler(
                    true);
            UnityApplicationBootstrap bootstrap =
                CreateBootstrap(
                    1,
                    shutdownHandler);
            TestStartupOwner startupOwner =
                _rootObject.GetComponent<TestStartupOwner>();

            InvokeAwake(bootstrap);
            startupOwner.Complete();
            await bootstrap
                .WaitForStartupAsync()
                .AsTask();

            Task sharedShutdown =
                bootstrap
                    .ShutdownAsync()
                    .AsTask();

            await shutdownHandler.Entered;

            using (CancellationTokenSource cancellationSource =
                   new CancellationTokenSource())
            {
                cancellationSource.Cancel();

                OperationCanceledException cancellation = null;

                try
                {
                    await bootstrap
                        .ShutdownAsync(cancellationSource.Token)
                        .AsTask();
                }
                catch (OperationCanceledException caught)
                {
                    cancellation = caught;
                }

                Assert.That(
                    cancellation,
                    Is.Not.Null);
            }

            shutdownHandler.Complete();
            await sharedShutdown;

            Assert.That(
                shutdownHandler.ShutdownCount,
                Is.EqualTo(1));
            Assert.That(
                bootstrap.Application,
                Is.Null);
        }

        [Test]
        public async Task ShutdownAsync_WhenHandlerFails_DisposesAndSharesFailure()
        {
            TestShutdownHandler shutdownHandler =
                new TestShutdownHandler(
                    false,
                    new InvalidOperationException(
                        "shutdown failed"));
            UnityApplicationBootstrap bootstrap =
                CreateBootstrap(
                    1,
                    shutdownHandler);
            TestStartupOwner startupOwner =
                _rootObject.GetComponent<TestStartupOwner>();

            InvokeAwake(bootstrap);
            startupOwner.Complete();
            await bootstrap
                .WaitForStartupAsync()
                .AsTask();

            AggregateException firstFailure = null;
            AggregateException repeatedFailure = null;

            try
            {
                await bootstrap
                    .ShutdownAsync()
                    .AsTask();
            }
            catch (AggregateException caught)
            {
                firstFailure = caught;
            }

            try
            {
                await bootstrap
                    .ShutdownAsync()
                    .AsTask();
            }
            catch (AggregateException caught)
            {
                repeatedFailure = caught;
            }

            Assert.That(
                firstFailure,
                Is.Not.Null);
            Assert.That(
                repeatedFailure,
                Is.SameAs(firstFailure));
            Assert.That(
                shutdownHandler.ShutdownCount,
                Is.EqualTo(1));
            Assert.That(
                bootstrap.Application,
                Is.Null);
        }

        [Test]
        public async Task ShutdownAsync_WhenCleanupIsPending_RetainsApplicationUntilRetry()
        {
            TestShutdownHandler handler = new TestShutdownHandler(
                exception: new InvalidOperationException("pending cleanup"),
                retryable: true);
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1, handler);
            InvokeAwake(bootstrap);
            _rootObject.GetComponent<TestStartupOwner>().Complete();
            await bootstrap.WaitForStartupAsync().AsTask();
            IApplication application = bootstrap.Application;
            try
            {
                AggregateException firstFailure = null;

                try
                {
                    await bootstrap.ShutdownAsync().AsTask();
                }
                catch (AggregateException caught)
                {
                    firstFailure = caught;
                }

                Assert.That(firstFailure, Is.Not.Null);
                Assert.That(bootstrap.Application, Is.SameAs(application));
                Assert.That(((IShutdownCleanupState)application).HasPendingCleanup, Is.True);
                Assert.That(() => application.Dispose(), Throws.InvalidOperationException);

                handler.AllowCleanupRetry();
                await bootstrap.ShutdownAsync().AsTask();
                await bootstrap.ShutdownAsync().AsTask();
                Assert.That(handler.ShutdownCount, Is.EqualTo(2));
                Assert.That(bootstrap.Application, Is.Null);
                Assert.Throws<ObjectDisposedException>(() => application.ShutdownAsync());
            }
            finally
            {
                handler.AllowCleanupRetry();
                await bootstrap.ShutdownAsync().AsTask();
            }
        }

        private UnityApplicationBootstrap CreateBootstrap(
            int startupOwnerCount,
            TestShutdownHandler shutdownHandler,
            bool addFailingConsumer = false)
        {
            _rootObject =
                new GameObject(
                    nameof(UnityApplicationBootstrapLifecycleTests));

            TestInstaller installer =
                _rootObject.AddComponent<TestInstaller>();
            installer.ShutdownHandler =
                shutdownHandler;

            if (addFailingConsumer)
            {
                _rootObject.AddComponent<FailingConsumer>();
            }

            for (int index = 0;
                 index < startupOwnerCount;
                 index++)
            {
                _rootObject.AddComponent<TestStartupOwner>();
            }

            UnityApplicationBootstrap bootstrap =
                _rootObject.AddComponent<UnityApplicationBootstrap>();

            DontDestroyOnLoadField.SetValue(
                bootstrap,
                false);

            return bootstrap;
        }

        private static void InvokeAwake(
            UnityApplicationBootstrap bootstrap)
        {
            try
            {
                AwakeMethod.Invoke(
                    bootstrap,
                    Array.Empty<object>());
            }
            catch (TargetInvocationException exception)
                when (exception.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(
                    exception.InnerException)
                    .Throw();
            }
        }

        private sealed class TestInstaller :
            UnityApplicationInstaller
        {
            public TestShutdownHandler ShutdownHandler { get; set; }

            public override void Install(
                ApplicationBuilder builder,
                UnityApplicationContext context)
            {
                if (ShutdownHandler != null)
                {
                    builder.Services.AddSingletonToCollection<
                        IApplicationShutdownHandler>(
                            ShutdownHandler);
                }
            }
        }

        private sealed class FailingConsumer :
            MonoBehaviour,
            IUnityApplicationConsumer
        {
            public void Initialize(
                IServiceProvider serviceProvider)
            {
                throw new InvalidOperationException(
                    "consumer failed");
            }
        }

        private sealed class TestStartupOwner :
            MonoBehaviour,
            IUnityApplicationStartConsumer
        {
            private readonly TaskCompletionSource<bool> _completion =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            public Exception StartupException { get; set; }

            public int StartCount { get; private set; }

            public bool CancellationObserved { get; private set; }

            public void Initialize(
                IServiceProvider serviceProvider)
            {
            }

            public UniTask StartApplicationAsync(
                CancellationToken cancellationToken = default)
            {
                StartCount++;

                if (StartupException != null)
                {
                    return UniTask.FromException(
                        StartupException);
                }

                return WaitAsync(
                    cancellationToken);
            }

            public void Complete()
            {
                _completion.TrySetResult(true);
            }

            private async UniTask WaitAsync(
                CancellationToken cancellationToken)
            {
                try
                {
                    await _completion.Task
                        .AsUniTask()
                        .AttachExternalCancellation(
                            cancellationToken);
                }
                catch (OperationCanceledException)
                    when (cancellationToken.IsCancellationRequested)
                {
                    CancellationObserved = true;
                    throw;
                }
            }
        }

        private sealed class TestShutdownHandler :
            IApplicationShutdownHandler,
            IShutdownCleanupState
        {
            private readonly TaskCompletionSource<bool> _entered =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            private readonly TaskCompletionSource<bool> _release;
            private readonly Exception _exception;
            private bool _allowCleanupRetry;

            public TestShutdownHandler(
                bool isBlocking = false,
                Exception exception = null,
                bool retryable = false)
            {
                _exception = exception;
                HasPendingCleanup = retryable;

                if (isBlocking)
                {
                    _release =
                        new TaskCompletionSource<bool>(
                            TaskCreationOptions.RunContinuationsAsynchronously);
                }
            }

            public int ShutdownCount { get; private set; }
            public bool HasPendingCleanup { get; private set; }

            public Task Entered =>
                _entered.Task;

            public Task ShutdownAsync(
                CancellationToken cancellationToken = default)
            {
                ShutdownCount++;
                _entered.TrySetResult(true);

                if (_exception != null && !_allowCleanupRetry)
                {
                    return Task.FromException(
                        _exception);
                }

                HasPendingCleanup = false;
                return _release?.Task
                    ?? Task.CompletedTask;
            }

            public void Complete()
            {
                _release?.TrySetResult(true);
            }

            public void AllowCleanupRetry()
            {
                _allowCleanupRetry = true;
            }
        }
    }
}
