using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Platforms.Unity.Bootstrap.Tests
{
    [Timeout(10000)]
    public sealed class UnityApplicationBootstrapLifecycleTests
    {
        private static readonly MethodInfo AwakeMethod = typeof(UnityApplicationBootstrap).GetMethod(
            "Awake",
            BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo DontDestroyOnLoadField = typeof(UnityApplicationBootstrap).GetField(
            "dontDestroyOnLoad",
            BindingFlags.Instance | BindingFlags.NonPublic);

        private readonly List<ReplacementHost> _replacementHosts = new List<ReplacementHost>();
        private GameObject _rootObject;
        private UnityApplicationBootstrap _bootstrap;
        private TestShutdownHandler _shutdownHandler;
        private TaskCompletionSource<bool> _startupRelease;
        private AggregateException _observedTerminalFailure;

        [TearDown]
        public async Task TearDown()
        {
            List<Exception> failures = new List<Exception>();
            _startupRelease?.TrySetResult(true);
            _shutdownHandler?.Complete();
            if (_shutdownHandler != null && _shutdownHandler.HasPendingCleanup)
            {
                _shutdownHandler.AllowCleanupRetry();
            }

            try
            {
                for (int index = _replacementHosts.Count - 1; index >= 0; index--)
                {
                    UnityApplicationBootstrap replacement = _replacementHosts[index].Bootstrap;
                    try
                    {
                        await replacement.ShutdownAsync().AsTask();
                        Assert.That(replacement.Application, Is.Null);
                    }
                    catch (Exception exception)
                    {
                        failures.Add(exception);
                    }
                }

                if (!ReferenceEquals(_bootstrap, null))
                {
                    try
                    {
                        await ShutdownPrimaryForTeardownAsync();
                        Assert.That(_bootstrap.Application, Is.Null);
                    }
                    catch (Exception exception)
                    {
                        failures.Add(exception);
                    }
                }
            }
            finally
            {
                foreach (ReplacementHost replacement in _replacementHosts)
                {
                    replacement.Destroy();
                }

                _replacementHosts.Clear();
                if (_rootObject != null)
                {
                    UnityEngine.Object.DestroyImmediate(_rootObject);
                }

                _rootObject = null;
                _bootstrap = null;
                _shutdownHandler = null;
                _startupRelease = null;
                _observedTerminalFailure = null;
            }

            if (failures.Count > 0)
            {
                throw new AggregateException("Bootstrap test teardown failed.", failures);
            }
        }

        private async Task ShutdownPrimaryForTeardownAsync()
        {
            try
            {
                await _bootstrap.ShutdownAsync().AsTask();
            }
            catch (AggregateException exception) when (
                ReferenceEquals(exception, _observedTerminalFailure) && _bootstrap.Application == null)
            {
                // The test already asserted this terminal failure.
            }
            catch (AggregateException exception) when (_shutdownHandler != null &&
                _shutdownHandler.IsExpectedFailure(exception) &&
                _bootstrap.Application is IShutdownCleanupState cleanup && cleanup.HasPendingCleanup)
            {
                // An in-flight injected failure can settle after the test releases its retry gate.
                _shutdownHandler.AllowCleanupRetry();
                await _bootstrap.ShutdownAsync().AsTask();
            }
        }

        // Awaits the task instead of blocking the main thread, which its continuation may need.
        private static async Task<TException> ExpectAsync<TException>(Task task) where TException : Exception
        {
            try
            {
                await task;
            }
            catch (TException exception)
            {
                return exception;
            }

            Assert.Fail("Expected " + typeof(TException).Name);
            return null;
        }

        [Test]
        public void Awake_WhenStartupOwnerIsMissing_RejectsComposition()
        {
            UnityApplicationBootstrap bootstrap = CreateBootstrap(0, null);

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => InvokeAwake(bootstrap));

            StringAssert.Contains("exactly one", exception.Message);
            Assert.That(bootstrap.Application, Is.Null);
        }

        [Test]
        public void Awake_WhenStartupOwnersAreDuplicated_RejectsComposition()
        {
            UnityApplicationBootstrap bootstrap = CreateBootstrap(2, null);

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => InvokeAwake(bootstrap));

            StringAssert.Contains("found 2", exception.Message);
            Assert.That(bootstrap.Application, Is.Null);
        }

        [Test]
        public async Task Awake_WhenConsumerInitializationFails_RunsOwnedShutdown()
        {
            TestShutdownHandler shutdownHandler = new TestShutdownHandler();
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1, shutdownHandler, true);

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => InvokeAwake(bootstrap));

            StringAssert.Contains("failed to initialize", exception.Message);

            await bootstrap.ShutdownAsync().AsTask();

            Assert.That(shutdownHandler.ShutdownCount, Is.EqualTo(1));
            Assert.That(bootstrap.Application, Is.Null);
        }

        [Test]
        public async Task Awake_WhenPreStartCleanupBlocks_PreservesOriginalFailureAndOwnership()
        {
            TestShutdownHandler shutdownHandler = new TestShutdownHandler(isBlocking: true);
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1, shutdownHandler, true);

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => InvokeAwake(bootstrap));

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
            TestShutdownHandler shutdownHandler = new TestShutdownHandler(
                exception: new InvalidOperationException("pending cleanup"),
                retryable: true);
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1, shutdownHandler, true);

            LogAssert.Expect(LogType.Exception, new Regex("pending cleanup", RegexOptions.Singleline));

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => InvokeAwake(bootstrap));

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
            TestShutdownHandler shutdownHandler = new TestShutdownHandler();
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1, shutdownHandler);
            TestStartupOwner startupOwner = _rootObject.GetComponent<TestStartupOwner>();

            InvokeAwake(bootstrap);
            startupOwner.Complete();

            await bootstrap.WaitForStartupAsync().AsTask();

            Assert.That(startupOwner.StartCount, Is.EqualTo(1));

            await bootstrap.ShutdownAsync().AsTask();
        }

        [Test]
        public async Task Startup_WhenOwnerFails_CleansUpAndPreservesFailure()
        {
            TestShutdownHandler shutdownHandler = new TestShutdownHandler();
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1, shutdownHandler);
            TestStartupOwner startupOwner = _rootObject.GetComponent<TestStartupOwner>();

            startupOwner.StartupException = new InvalidOperationException("startup failed");

            LogAssert.Expect(LogType.Exception, new Regex("startup failed", RegexOptions.Singleline));

            InvokeAwake(bootstrap);

            InvalidOperationException exception = null;

            try
            {
                await bootstrap.WaitForStartupAsync().AsTask();
            }
            catch (InvalidOperationException caught)
            {
                exception = caught;
            }

            Assert.That(exception, Is.Not.Null);
            StringAssert.Contains("failed to start", exception.Message);

            await bootstrap.ShutdownAsync().AsTask();

            Assert.That(shutdownHandler.ShutdownCount, Is.EqualTo(1));
            Assert.That(bootstrap.Application, Is.Null);
        }

        [Test]
        public async Task ShutdownAsync_WhenStartupIsActive_CancelsAndCleansUpOnce()
        {
            TestShutdownHandler shutdownHandler = new TestShutdownHandler();
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1, shutdownHandler);
            TestStartupOwner startupOwner = _rootObject.GetComponent<TestStartupOwner>();

            InvokeAwake(bootstrap);

            await UniTask.Yield();

            await bootstrap.ShutdownAsync().AsTask();
            await bootstrap.ShutdownAsync().AsTask();

            Assert.That(startupOwner.CancellationObserved, Is.True);
            Assert.That(shutdownHandler.ShutdownCount, Is.EqualTo(1));
            Assert.That(bootstrap.Application, Is.Null);
        }

        [Test]
        public async Task ShutdownAsync_WhenCallerCancels_SharedCleanupContinues()
        {
            TestShutdownHandler shutdownHandler = new TestShutdownHandler(true);
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1, shutdownHandler);
            TestStartupOwner startupOwner = _rootObject.GetComponent<TestStartupOwner>();

            InvokeAwake(bootstrap);
            startupOwner.Complete();
            await bootstrap.WaitForStartupAsync().AsTask();

            Task sharedShutdown = bootstrap.ShutdownAsync().AsTask();

            await shutdownHandler.Entered;

            using (CancellationTokenSource cancellationSource = new CancellationTokenSource())
            {
                cancellationSource.Cancel();

                OperationCanceledException cancellation = null;

                try
                {
                    await bootstrap.ShutdownAsync(cancellationSource.Token).AsTask();
                }
                catch (OperationCanceledException caught)
                {
                    cancellation = caught;
                }

                Assert.That(cancellation, Is.Not.Null);
            }

            shutdownHandler.Complete();
            await sharedShutdown;

            Assert.That(shutdownHandler.ShutdownCount, Is.EqualTo(1));
            Assert.That(bootstrap.Application, Is.Null);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ShutdownAsync_WhenStartupRetainsCleanup_WaitsBeforeReleasingDependencies(bool lateFailure)
        {
            TestShutdownHandler handler = new TestShutdownHandler();
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1, handler);
            TestStartupOwner owner = _rootObject.GetComponent<TestStartupOwner>();
            TaskCompletionSource<bool> release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _startupRelease = release;
            IServiceProvider services = null;
            CancellationToken startupToken = default;
            bool dependenciesAvailableAtSettlement = false;
            InvalidOperationException failure = lateFailure ? new InvalidOperationException("late startup cleanup failure") : null;
            owner.InitializeCallback = provider => services = provider;
            owner.StartCallback = async token =>
            {
                startupToken = token;
                await release.Task;
                dependenciesAvailableAtSettlement = ReferenceEquals(services.GetRequiredService<IUnityApplicationLifetime>(), bootstrap);
                if (failure != null)
                {
                    throw failure;
                }

                token.ThrowIfCancellationRequested();
            };

            if (lateFailure)
            {
                LogAssert.Expect(LogType.Exception, new Regex("late startup cleanup failure", RegexOptions.Singleline));
            }

            InvokeAwake(bootstrap);
            IApplication ownedApplication = bootstrap.Application;
            Task startup = bootstrap.WaitForStartupAsync().AsTask();
            Task shutdown = bootstrap.ShutdownAsync().AsTask();
            Task repeatedShutdown = bootstrap.ShutdownAsync().AsTask();

            using (CancellationTokenSource observer = new CancellationTokenSource())
            {
                try
                {
                    Task startupObserver = bootstrap.WaitForStartupAsync(observer.Token).AsTask();
                    Task shutdownObserver = bootstrap.ShutdownAsync(observer.Token).AsTask();
                    observer.Cancel();

                    OperationCanceledException startupWaitCancellation = await ExpectAsync<OperationCanceledException>(startupObserver);
                    OperationCanceledException shutdownWaitCancellation = await ExpectAsync<OperationCanceledException>(shutdownObserver);
                    Assert.That(startupWaitCancellation.CancellationToken, Is.EqualTo(observer.Token));
                    Assert.That(shutdownWaitCancellation.CancellationToken, Is.EqualTo(observer.Token));
                    Assert.That(startupToken.IsCancellationRequested, Is.True);
                    Assert.That(startup.IsCompleted, Is.False);
                    Assert.That(shutdown.IsCompleted, Is.False);
                    Assert.That(repeatedShutdown.IsCompleted, Is.False);
                    Assert.That(handler.ShutdownCount, Is.Zero);
                    Assert.That(bootstrap.Application, Is.SameAs(ownedApplication));
                    Assert.That(services.GetRequiredService<IUnityApplicationLifetime>(), Is.SameAs(bootstrap));

                    release.TrySetResult(true);
                    if (lateFailure)
                    {
                        InvalidOperationException actual = await ExpectAsync<InvalidOperationException>(startup);
                        Assert.That(actual.InnerException, Is.SameAs(failure));
                        InvalidOperationException repeated = await ExpectAsync<InvalidOperationException>(
                            bootstrap.WaitForStartupAsync().AsTask());
                        Assert.That(repeated, Is.SameAs(actual));
                    }
                    else
                    {
                        OperationCanceledException actual = await ExpectAsync<OperationCanceledException>(startup);
                        Assert.That(actual.CancellationToken, Is.EqualTo(startupToken));
                        OperationCanceledException repeated = await ExpectAsync<OperationCanceledException>(
                            bootstrap.WaitForStartupAsync().AsTask());
                        Assert.That(repeated.CancellationToken, Is.EqualTo(startupToken));
                    }

                    await Task.WhenAll(shutdown, repeatedShutdown);
                    Assert.That(dependenciesAvailableAtSettlement, Is.True);
                    Assert.That(owner.StartCount, Is.EqualTo(1));
                    Assert.That(handler.ShutdownCount, Is.EqualTo(1));
                    Assert.That(bootstrap.Application, Is.Null);
                }
                finally
                {
                    release.TrySetResult(true);
                    await bootstrap.ShutdownAsync().AsTask();
                }
            }
        }

        [Test]
        public async Task ShutdownAsync_WhenHandlerFails_DisposesAndSharesFailure()
        {
            TestShutdownHandler shutdownHandler = new TestShutdownHandler(false, new InvalidOperationException("shutdown failed"));
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1, shutdownHandler);
            TestStartupOwner startupOwner = _rootObject.GetComponent<TestStartupOwner>();

            InvokeAwake(bootstrap);
            startupOwner.Complete();
            await bootstrap.WaitForStartupAsync().AsTask();

            AggregateException firstFailure = null;
            AggregateException repeatedFailure = null;

            try
            {
                await bootstrap.ShutdownAsync().AsTask();
            }
            catch (AggregateException caught)
            {
                firstFailure = caught;
            }

            try
            {
                await bootstrap.ShutdownAsync().AsTask();
            }
            catch (AggregateException caught)
            {
                repeatedFailure = caught;
            }

            Assert.That(firstFailure, Is.Not.Null);
            Assert.That(repeatedFailure, Is.SameAs(firstFailure));
            Assert.That(shutdownHandler.IsExpectedFailure(firstFailure), Is.True);
            _observedTerminalFailure = firstFailure;
            Assert.That(shutdownHandler.ShutdownCount, Is.EqualTo(1));
            Assert.That(bootstrap.Application, Is.Null);
        }

        [Test]
        public async Task OnDestroy_AfterTerminalShutdownFailure_DoesNotLogFailureAgain()
        {
            TestShutdownHandler handler = new TestShutdownHandler(exception: new InvalidOperationException("terminal shutdown failure"));
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1, handler);
            TestStartupOwner owner = _rootObject.GetComponent<TestStartupOwner>();
            InvokeAwake(bootstrap);
            owner.Complete();
            await bootstrap.WaitForStartupAsync().AsTask();

            AggregateException failure = await ExpectAsync<AggregateException>(bootstrap.ShutdownAsync().AsTask());
            Assert.That(handler.IsExpectedFailure(failure), Is.True);
            _observedTerminalFailure = failure;
            Assert.That(bootstrap.Application, Is.Null);

            MethodInfo onDestroy = typeof(UnityApplicationBootstrap).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(onDestroy, Is.Not.Null);
            onDestroy.Invoke(bootstrap, null);

            AggregateException repeated = await ExpectAsync<AggregateException>(bootstrap.ShutdownAsync().AsTask());
            Assert.That(repeated, Is.SameAs(failure));
            Assert.That(handler.ShutdownCount, Is.EqualTo(1));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public async Task ShutdownAsync_WhenPreparationPending_WaitsBeforeNeutralSceneAndHandlers()
        {
            // Shutdown creates its neutral scene with SceneManager.CreateScene, which Unity allows only in Play Mode.
            Assume.That(Application.isPlaying, Is.True, "Needs Play Mode: SceneManager.CreateScene is unavailable in Edit Mode.");

            const string neutralSceneName = "__UnityArchitectShutdown";
            Scene previousActive = SceneManager.GetActiveScene();
            Scene existingNeutral = SceneManager.GetSceneByName(neutralSceneName);
            Scene initial = SceneManager.CreateScene("ShutdownPreparationInitial_" + Guid.NewGuid().ToString("N"));
            Scene replacement = SceneManager.CreateScene("ShutdownPreparationReplacement_" + Guid.NewGuid().ToString("N"));
            TestShutdownHandler handler = new TestShutdownHandler();
            ControlledPreparation preparation = new ControlledPreparation();
            Task shutdown = null;
            try
            {
                UnityApplicationBootstrap bootstrap = CreateBootstrap(1, handler);
                SceneManager.MoveGameObjectToScene(_rootObject, initial);
                _rootObject.GetComponent<TestInstaller>().Preparation = preparation;
                InvokeAwake(bootstrap);
                _rootObject.GetComponent<TestStartupOwner>().Complete();
                await bootstrap.WaitForStartupAsync().AsTask();

                SceneManager.MoveGameObjectToScene(_rootObject, replacement);
                Assert.That(SceneManager.SetActiveScene(replacement), Is.True);
                Assert.That(EditorSceneManager.CloseScene(initial, true), Is.True);
                Assert.That(bootstrap.Application.Services.GetRequiredService<IInitialSceneReleaseService>().IsReleased, Is.True);

                handler.OnShutdown = () => Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(neutralSceneName));
                shutdown = bootstrap.ShutdownAsync().AsTask();
                await preparation.Entered;
                Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(replacement));
                Assert.That(handler.ShutdownCount, Is.Zero);
                Assert.That(shutdown.IsCompleted, Is.False);

                preparation.Complete();
                await shutdown;
                Assert.That(handler.ShutdownCount, Is.EqualTo(1));
                Assert.That(bootstrap.Application, Is.Null);
            }
            finally
            {
                preparation.Complete();
                if (shutdown != null)
                {
                    await shutdown;
                }

                if (previousActive.IsValid() && previousActive.isLoaded)
                {
                    SceneManager.SetActiveScene(previousActive);
                    if (_rootObject != null)
                    {
                        SceneManager.MoveGameObjectToScene(_rootObject, previousActive);
                    }
                }

                if (initial.IsValid() && initial.isLoaded)
                {
                    EditorSceneManager.CloseScene(initial, true);
                }

                if (replacement.IsValid() && replacement.isLoaded)
                {
                    EditorSceneManager.CloseScene(replacement, true);
                }

                Scene neutral = SceneManager.GetSceneByName(neutralSceneName);
                if (!existingNeutral.IsValid() && neutral.IsValid() && neutral.isLoaded)
                {
                    EditorSceneManager.CloseScene(neutral, true);
                }
            }
        }

        [Test]
        public async Task ShutdownAsync_WhenPreparationFails_RetainsApplicationAndAllowsRetry()
        {
            TestShutdownHandler handler = new TestShutdownHandler();
            ControlledPreparation preparation = new ControlledPreparation();
            InvalidOperationException primary = new InvalidOperationException("preparation failed");
            preparation.Failure = primary;
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1, handler);
            _rootObject.GetComponent<TestInstaller>().Preparation = preparation;
            InvokeAwake(bootstrap);
            _rootObject.GetComponent<TestStartupOwner>().Complete();
            await bootstrap.WaitForStartupAsync().AsTask();
            IApplication application = bootstrap.Application;
            try
            {
                AggregateException observed = null;
                try
                {
                    await bootstrap.ShutdownAsync().AsTask();
                }
                catch (AggregateException exception)
                {
                    observed = exception;
                }

                Assert.That(observed, Is.Not.Null);
                Assert.That(observed.Flatten().InnerExceptions, Does.Contain(primary));
                Assert.That(bootstrap.Application, Is.SameAs(application));
                Assert.That(handler.ShutdownCount, Is.Zero);
                Assert.That(preparation.CallCount, Is.EqualTo(1));
                preparation.Failure = null;
                preparation.Complete();
                await bootstrap.ShutdownAsync().AsTask();
                Assert.That(preparation.CallCount, Is.EqualTo(2));
                Assert.That(handler.ShutdownCount, Is.EqualTo(1));
                Assert.That(bootstrap.Application, Is.Null);
            }
            finally
            {
                preparation.Failure = null;
                preparation.Complete();
                await bootstrap.ShutdownAsync().AsTask();
            }
        }

        private sealed class ControlledPreparation : IUnityApplicationShutdownPreparation
        {
            private readonly TaskCompletionSource<bool> _entered = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            private readonly TaskCompletionSource<bool> _completion = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);

            public Task Entered => _entered.Task;
            public int CallCount { get; private set; }
            public Exception Failure { get; set; }

            public Task PrepareForShutdownAsync()
            {
                CallCount++;
                _entered.TrySetResult(true);
                return Failure != null ? Task.FromException(Failure) : _completion.Task;
            }

            public void Complete() => _completion.TrySetResult(true);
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

        [Test]
        public async Task Awake_WhenConsumerIsInactive_InitializesOnce()
        {
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1, null);
            TestStartupOwner owner = _rootObject.GetComponent<TestStartupOwner>();
            GameObject child = new GameObject("InactiveConsumer");
            child.transform.SetParent(_rootObject.transform);
            child.SetActive(false);
            RecordingConsumer consumer = child.AddComponent<RecordingConsumer>();

            InvokeAwake(bootstrap);
            try
            {
                owner.Complete();
                await bootstrap.WaitForStartupAsync().AsTask();

                Assert.That(consumer.InitializeCount, Is.EqualTo(1));
                Assert.That(owner.StartCount, Is.EqualTo(1));
            }
            finally
            {
                owner.Complete();
                await bootstrap.ShutdownAsync().AsTask();
            }
        }

        [Test]
        public async Task Awake_WhenInstallerCreatesStartupOwner_DiscoversAfterInstall()
        {
            UnityApplicationBootstrap bootstrap = CreateBootstrap(0, null);
            _rootObject.GetComponent<TestInstaller>().CreatesStartupOwner = true;

            InvokeAwake(bootstrap);
            TestStartupOwner owner = _rootObject.GetComponent<TestStartupOwner>();
            try
            {
                Assert.That(owner, Is.Not.Null);
                owner.Complete();
                await bootstrap.WaitForStartupAsync().AsTask();

                Assert.That(owner.StartCount, Is.EqualTo(1));
            }
            finally
            {
                owner?.Complete();
                await bootstrap.ShutdownAsync().AsTask();
            }
        }

        [Test]
        public async Task Awake_WhenConsumerObservesStartup_SharesPublishedTask()
        {
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1, null);
            TestStartupOwner owner = _rootObject.GetComponent<TestStartupOwner>();
            Task observed = null;
            owner.InitializeCallback = provider =>
            {
                observed = provider.GetRequiredService<IUnityApplicationLifetime>().WaitForStartupAsync().AsTask();
                Assert.That(observed.IsCompleted, Is.False);
            };

            InvokeAwake(bootstrap);
            try
            {
                Assert.That(observed, Is.Not.Null);
                Assert.That(observed.IsCompleted, Is.False);
                owner.Complete();
                await observed;
                Assert.That(owner.StartCount, Is.EqualTo(1));
            }
            finally
            {
                owner.Complete();
                await bootstrap.ShutdownAsync().AsTask();
            }
        }

        [Test]
        public async Task Awake_WhenInstallerRequestsShutdown_WaitsForComposition()
        {
            TestShutdownHandler handler = new TestShutdownHandler();
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1, handler);
            TestStartupOwner owner = _rootObject.GetComponent<TestStartupOwner>();
            Task shutdown = null;
            _rootObject.GetComponent<TestInstaller>().InstallCallback = () =>
            {
                shutdown = bootstrap.ShutdownAsync().AsTask();
                Assert.That(shutdown.IsCompleted, Is.False);
                Assert.That(handler.ShutdownCount, Is.Zero);
            };

            InvokeAwake(bootstrap);
            Assert.That(shutdown, Is.Not.Null);
            await shutdown;

            Assert.That(owner.StartCount, Is.Zero);
            Assert.That(handler.ShutdownCount, Is.EqualTo(1));
            Assert.That(bootstrap.Application, Is.Null);
            await ExpectAsync<OperationCanceledException>(bootstrap.WaitForStartupAsync().AsTask());
        }

        [Test]
        public async Task Awake_WhenConsumerRequestsShutdown_RetainsApplicationUntilCallbackReturns()
        {
            TestShutdownHandler handler = new TestShutdownHandler();
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1, handler);
            TestStartupOwner owner = _rootObject.GetComponent<TestStartupOwner>();
            Task shutdown = null;
            owner.InitializeCallback = provider =>
            {
                IApplication application = bootstrap.Application;
                IUnityApplicationLifetime lifetime = provider.GetRequiredService<IUnityApplicationLifetime>();
                shutdown = lifetime.ShutdownAsync().AsTask();

                Assert.That(shutdown.IsCompleted, Is.False);
                Assert.That(handler.ShutdownCount, Is.Zero);
                Assert.That(bootstrap.Application, Is.SameAs(application));
                Assert.That(provider.GetRequiredService<IUnityApplicationLifetime>(), Is.SameAs(lifetime));
            };

            InvokeAwake(bootstrap);
            Assert.That(shutdown, Is.Not.Null);
            await shutdown;

            Assert.That(owner.StartCount, Is.Zero);
            Assert.That(handler.ShutdownCount, Is.EqualTo(1));
            Assert.That(bootstrap.Application, Is.Null);
        }

        [Test]
        public async Task Awake_WhenStartupOwnerRequestsShutdown_WaitsForOwnerCompletion()
        {
            TestShutdownHandler handler = new TestShutdownHandler();
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1, handler);
            TestStartupOwner owner = _rootObject.GetComponent<TestStartupOwner>();
            TaskCompletionSource<bool> release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _startupRelease = release;
            Task shutdown = null;
            owner.StartCallback = async token =>
            {
                shutdown = bootstrap.ShutdownAsync().AsTask();
                Assert.That(shutdown.IsCompleted, Is.False);
                Assert.That(token.IsCancellationRequested, Is.True);
                await release.Task;
                token.ThrowIfCancellationRequested();
            };

            InvokeAwake(bootstrap);
            try
            {
                Assert.That(shutdown, Is.Not.Null);
                Assert.That(shutdown.IsCompleted, Is.False);
                Assert.That(handler.ShutdownCount, Is.Zero);
                Assert.That(bootstrap.Application, Is.Not.Null);

                release.TrySetResult(true);
                await shutdown;
                await ExpectAsync<OperationCanceledException>(bootstrap.WaitForStartupAsync().AsTask());
                Assert.That(handler.ShutdownCount, Is.EqualTo(1));
                Assert.That(bootstrap.Application, Is.Null);
            }
            finally
            {
                release.TrySetResult(true);
                await bootstrap.ShutdownAsync().AsTask();
            }
        }

        [Test]
        public async Task Awake_WhenInitializationFails_PreservesSynchronousFailureInStartupTask()
        {
            TestShutdownHandler handler = new TestShutdownHandler();
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1, handler, true);

            InvalidOperationException original = Assert.Throws<InvalidOperationException>(() => InvokeAwake(bootstrap));
            InvalidOperationException observed = await ExpectAsync<InvalidOperationException>(bootstrap.WaitForStartupAsync().AsTask());
            await bootstrap.ShutdownAsync().AsTask();

            Assert.That(observed, Is.SameAs(original));
            Assert.That(handler.ShutdownCount, Is.EqualTo(1));
            Assert.That(bootstrap.Application, Is.Null);
        }

        [Test]
        public async Task Awake_WhenInitializationRequestsCancellation_SkipsRemainingConsumersAndStartup()
        {
            TestShutdownHandler handler = new TestShutdownHandler();
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1, handler);
            TestStartupOwner owner = _rootObject.GetComponent<TestStartupOwner>();
            GameObject child = new GameObject("LaterConsumer");
            child.transform.SetParent(_rootObject.transform);
            RecordingConsumer later = child.AddComponent<RecordingConsumer>();
            Task shutdown = null;
            owner.InitializeCallback = provider =>
                shutdown = provider.GetRequiredService<IUnityApplicationLifetime>().ShutdownAsync().AsTask();

            InvokeAwake(bootstrap);
            Assert.That(shutdown, Is.Not.Null);
            await shutdown;

            Assert.That(later.InitializeCount, Is.Zero);
            Assert.That(owner.StartCount, Is.Zero);
            Assert.That(handler.ShutdownCount, Is.EqualTo(1));
            await ExpectAsync<OperationCanceledException>(bootstrap.WaitForStartupAsync().AsTask());
        }

        [Test]
        public async Task ShutdownAsync_WhenCalledBeforeAwake_DoesNotPoisonLaterShutdown()
        {
            TestShutdownHandler handler = new TestShutdownHandler();
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1, handler);
            TestStartupOwner owner = _rootObject.GetComponent<TestStartupOwner>();
            await bootstrap.ShutdownAsync().AsTask();
            Assert.Throws<InvalidOperationException>(() => bootstrap.WaitForStartupAsync());

            InvokeAwake(bootstrap);
            try
            {
                owner.Complete();
                await bootstrap.WaitForStartupAsync().AsTask();
                await bootstrap.ShutdownAsync().AsTask();

                Assert.That(owner.StartCount, Is.EqualTo(1));
                Assert.That(handler.ShutdownCount, Is.EqualTo(1));
                Assert.That(bootstrap.Application, Is.Null);
            }
            finally
            {
                owner.Complete();
                await bootstrap.ShutdownAsync().AsTask();
            }
        }

        [Test]
        public async Task Awake_WhenAnotherBootstrapIsActive_RejectsReplacement()
        {
            UnityApplicationBootstrap first = CreateBootstrap(1, null);
            InvokeAwake(first);
            ReplacementHost replacement = CreateReplacementHost();
            try
            {
                AssertReplacementRejected(replacement.Bootstrap);
                Assert.That(first.Application, Is.Not.Null);
            }
            finally
            {
                await first.ShutdownAsync().AsTask();
            }
        }

        [Test]
        public async Task Awake_WhenFirstAwakeFailsAndCleanupBlocks_RetainsOwnership()
        {
            TestShutdownHandler handler = new TestShutdownHandler(isBlocking: true);
            UnityApplicationBootstrap first = CreateBootstrap(1, handler, true);
            Assert.Throws<InvalidOperationException>(() => InvokeAwake(first));

            ReplacementHost replacement = CreateReplacementHost();
            try
            {
                await handler.Entered;
                AssertReplacementRejected(replacement.Bootstrap);
                Assert.That(first.Application, Is.Not.Null);
            }
            finally
            {
                handler.Complete();
                await first.ShutdownAsync().AsTask();
            }
        }

        [Test]
        public async Task Awake_WhenShutdownHasPendingCleanup_RejectsReplacement()
        {
            TestShutdownHandler handler = new TestShutdownHandler(
                exception: new InvalidOperationException("pending cleanup"),
                retryable: true);
            UnityApplicationBootstrap first = CreateBootstrap(1, handler);
            InvokeAwake(first);
            _rootObject.GetComponent<TestStartupOwner>().Complete();
            await first.WaitForStartupAsync().AsTask();

            ReplacementHost replacement = CreateReplacementHost();
            try
            {
                await ExpectAsync<AggregateException>(first.ShutdownAsync().AsTask());
                AssertReplacementRejected(replacement.Bootstrap);
                Assert.That(first.Application, Is.Not.Null);
            }
            finally
            {
                handler.AllowCleanupRetry();
                await first.ShutdownAsync().AsTask();
            }
        }

        [Test]
        public async Task Awake_WhenDestroyedHostHasRunningCleanup_RejectsReplacement()
        {
            TestShutdownHandler handler = new TestShutdownHandler(isBlocking: true);
            UnityApplicationBootstrap first = CreateBootstrap(1, handler);
            InvokeAwake(first);
            _rootObject.GetComponent<TestStartupOwner>().Complete();
            await first.WaitForStartupAsync().AsTask();

            Task shutdown = first.ShutdownAsync().AsTask();
            await handler.Entered;
            UnityEngine.Object.DestroyImmediate(_rootObject);
            _rootObject = null;
            ReplacementHost replacement = CreateReplacementHost();
            try
            {
                Assert.That(first == null, Is.True);
                Assert.That(ReferenceEquals(first, null), Is.False);
                Assert.That(first.Application, Is.Not.Null);
                AssertReplacementRejected(replacement.Bootstrap);
            }
            finally
            {
                handler.Complete();
                await shutdown;
            }

            replacement.Configure();
            await StartReplacementAndShutdownAsync(replacement);
        }

        [Test]
        public async Task Awake_WhenPendingCleanupRetrySucceeds_AllowsReplacement()
        {
            TestShutdownHandler handler = new TestShutdownHandler(
                exception: new InvalidOperationException("pending cleanup"),
                retryable: true);
            UnityApplicationBootstrap first = CreateBootstrap(1, handler);
            InvokeAwake(first);
            TestStartupOwner owner = _rootObject.GetComponent<TestStartupOwner>();
            owner.Complete();
            await first.WaitForStartupAsync().AsTask();

            ReplacementHost replacement = CreateReplacementHost();
            try
            {
                await ExpectAsync<AggregateException>(first.ShutdownAsync().AsTask());
                AssertReplacementRejected(replacement.Bootstrap);
            }
            finally
            {
                handler.AllowCleanupRetry();
                await first.ShutdownAsync().AsTask();
            }

            UnityEngine.Object.DestroyImmediate(owner);
            replacement.Configure();
            await StartReplacementAndShutdownAsync(replacement);
            Assert.That(handler.ShutdownCount, Is.EqualTo(2));
        }

        [Test]
        public async Task Awake_WhenShutdownFailsTerminallyAfterDisposal_AllowsReplacement()
        {
            TestShutdownHandler handler = new TestShutdownHandler(exception: new InvalidOperationException("terminal failure"));
            UnityApplicationBootstrap first = CreateBootstrap(1, handler);
            InvokeAwake(first);
            TestStartupOwner owner = _rootObject.GetComponent<TestStartupOwner>();
            owner.Complete();
            await first.WaitForStartupAsync().AsTask();

            AggregateException failure = await ExpectAsync<AggregateException>(first.ShutdownAsync().AsTask());
            Assert.That(handler.IsExpectedFailure(failure), Is.True);
            _observedTerminalFailure = failure;
            Assert.That(first.Application, Is.Null);
            UnityEngine.Object.DestroyImmediate(owner);

            ReplacementHost replacement = CreateReplacementHost();
            replacement.Configure();
            await StartReplacementAndShutdownAsync(replacement);
        }

        [Test]
        public async Task ShutdownAsync_WhenOldBootstrapIsCalledAgain_DoesNotReleaseReplacementOwnership()
        {
            UnityApplicationBootstrap first = CreateBootstrap(1, null);
            InvokeAwake(first);
            await first.ShutdownAsync().AsTask();
            UnityEngine.Object.DestroyImmediate(_rootObject.GetComponent<TestStartupOwner>());

            ReplacementHost replacement = CreateReplacementHost();
            ReplacementHost third = CreateReplacementHost();
            replacement.Configure();
            InvokeAwake(replacement.Bootstrap);
            try
            {
                await first.ShutdownAsync().AsTask();
                AssertReplacementRejected(third.Bootstrap);
                Assert.That(replacement.Bootstrap.Application, Is.Not.Null);
            }
            finally
            {
                await replacement.Bootstrap.ShutdownAsync().AsTask();
            }
        }

        private static void AssertReplacementRejected(UnityApplicationBootstrap replacement)
        {
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => InvokeAwake(replacement));
            StringAssert.Contains("Only one Unity application bootstrap", exception.Message);
            Assert.That(replacement.Application, Is.Null);
        }

        private static async Task StartReplacementAndShutdownAsync(ReplacementHost replacement)
        {
            InvokeAwake(replacement.Bootstrap);
            try
            {
                replacement.Owner.Complete();
                await replacement.Bootstrap.WaitForStartupAsync().AsTask();
                Assert.That(replacement.Bootstrap.Application, Is.Not.Null);
            }
            finally
            {
                await replacement.Bootstrap.ShutdownAsync().AsTask();
            }
        }

        private ReplacementHost CreateReplacementHost()
        {
            ReplacementHost replacement = new ReplacementHost();
            _replacementHosts.Add(replacement);
            return replacement;
        }

        private sealed class ReplacementHost
        {
            private readonly GameObject _host;

            public UnityApplicationBootstrap Bootstrap { get; }
            public TestStartupOwner Owner { get; private set; }

            public ReplacementHost()
            {
                _host = new GameObject(nameof(ReplacementHost));
                Bootstrap = _host.AddComponent<UnityApplicationBootstrap>();
                DontDestroyOnLoadField.SetValue(Bootstrap, false);
            }

            public void Configure()
            {
                _host.AddComponent<TestInstaller>();
                Owner = _host.AddComponent<TestStartupOwner>();
            }

            public void Destroy()
            {
                if (_host != null)
                {
                    UnityEngine.Object.DestroyImmediate(_host);
                }
            }
        }

        [Test]
        public async Task Awake_AfterValidation_RegistersRuntimeLifecycleServices()
        {
            TestShutdownHandler handler = new TestShutdownHandler();
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1, handler);
            TestStartupOwner owner = _rootObject.GetComponent<TestStartupOwner>();
            bootstrap.ValidateComposition();
            bootstrap.ValidateComposition();

            InvokeAwake(bootstrap);
            try
            {
                IServiceProvider services = bootstrap.Application.Services;
                IUnityApplicationLifetime lifetime = services.GetRequiredService<IUnityApplicationLifetime>();
                IInitialSceneReleaseService sceneRelease = services.GetRequiredService<IInitialSceneReleaseService>();
                UnityApplicationContext context = services.GetRequiredService<UnityApplicationContext>();

                Assert.That(context.IsValidation, Is.False);
                Assert.That(lifetime, Is.SameAs(bootstrap));
                Assert.That(sceneRelease.IsReleased, Is.False);
                using (CancellationTokenSource cancellation = new CancellationTokenSource())
                {
                    cancellation.Cancel();
                    Assert.Catch<OperationCanceledException>(() => sceneRelease.ReleaseAsync(cancellation.Token));
                }

                owner.Complete();
                await lifetime.WaitForStartupAsync().AsTask();
                await lifetime.ShutdownAsync().AsTask();

                Assert.That(owner.StartCount, Is.EqualTo(1));
                Assert.That(handler.ShutdownCount, Is.EqualTo(1));
                Assert.That(bootstrap.Application, Is.Null);
            }
            finally
            {
                owner.Complete();
                await bootstrap.ShutdownAsync().AsTask();
            }
        }

        private sealed class RecordingConsumer : MonoBehaviour, IUnityApplicationConsumer
        {
            public int InitializeCount { get; private set; }

            public void Initialize(IServiceProvider serviceProvider)
            {
                InitializeCount++;
            }
        }

        private UnityApplicationBootstrap CreateBootstrap(
            int startupOwnerCount,
            TestShutdownHandler shutdownHandler,
            bool addFailingConsumer = false)
        {
            _rootObject = new GameObject(nameof(UnityApplicationBootstrapLifecycleTests));

            TestInstaller installer = _rootObject.AddComponent<TestInstaller>();
            installer.ShutdownHandler = shutdownHandler;

            if (addFailingConsumer)
            {
                _rootObject.AddComponent<FailingConsumer>();
            }

            for (int index = 0; index < startupOwnerCount; index++)
            {
                _rootObject.AddComponent<TestStartupOwner>();
            }

            UnityApplicationBootstrap bootstrap = _rootObject.AddComponent<UnityApplicationBootstrap>();

            DontDestroyOnLoadField.SetValue(bootstrap, false);

            _bootstrap = bootstrap;
            _shutdownHandler = shutdownHandler;
            return bootstrap;
        }

        private static void InvokeAwake(UnityApplicationBootstrap bootstrap)
        {
            try
            {
                AwakeMethod.Invoke(bootstrap, Array.Empty<object>());
            }
            catch (TargetInvocationException exception)
                when (exception.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
            }
        }

        private sealed class TestInstaller : UnityApplicationInstaller
        {
            public TestShutdownHandler ShutdownHandler { get; set; }
            public IUnityApplicationShutdownPreparation Preparation { get; set; }
            public bool CreatesStartupOwner { get; set; }
            public Action InstallCallback { get; set; }

            public override void Install(ApplicationBuilder builder, UnityApplicationContext context)
            {
                InstallCallback?.Invoke();
                if (CreatesStartupOwner)
                {
                    gameObject.AddComponent<TestStartupOwner>();
                }

                if (Preparation != null)
                {
                    builder.Services.AddSingletonToCollection<IUnityApplicationShutdownPreparation>(Preparation);
                }

                if (ShutdownHandler != null)
                {
                    builder.Services.AddSingletonToCollection<IApplicationShutdownHandler>(ShutdownHandler);
                }
            }
        }

        private sealed class FailingConsumer : MonoBehaviour, IUnityApplicationConsumer
        {
            public void Initialize(IServiceProvider serviceProvider)
            {
                throw new InvalidOperationException("consumer failed");
            }
        }

        private sealed class TestStartupOwner : MonoBehaviour, IUnityApplicationStartConsumer
        {
            private readonly TaskCompletionSource<bool> _completion = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);

            public Exception StartupException { get; set; }
            public Action<IServiceProvider> InitializeCallback { get; set; }
            public Func<CancellationToken, UniTask> StartCallback { get; set; }

            public int StartCount { get; private set; }

            public bool CancellationObserved { get; private set; }

            public void Initialize(IServiceProvider serviceProvider)
            {
                InitializeCallback?.Invoke(serviceProvider);
            }

            public UniTask StartApplicationAsync(CancellationToken cancellationToken = default)
            {
                StartCount++;
                if (StartCallback != null)
                {
                    return StartCallback(cancellationToken);
                }

                if (StartupException != null)
                {
                    return UniTask.FromException(StartupException);
                }

                return WaitAsync(cancellationToken);
            }

            public void Complete()
            {
                _completion.TrySetResult(true);
            }

            private async UniTask WaitAsync(CancellationToken cancellationToken)
            {
                try
                {
                    await _completion.Task.AsUniTask().AttachExternalCancellation(cancellationToken);
                }
                catch (OperationCanceledException)
                    when (cancellationToken.IsCancellationRequested)
                {
                    CancellationObserved = true;
                    throw;
                }
            }
        }

        private sealed class TestShutdownHandler : IApplicationShutdownHandler, IShutdownCleanupState
        {
            private readonly TaskCompletionSource<bool> _entered = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            private readonly TaskCompletionSource<bool> _release;
            private readonly Exception _exception;
            private bool _allowCleanupRetry;

            public TestShutdownHandler(bool isBlocking = false, Exception exception = null, bool retryable = false)
            {
                _exception = exception;
                HasPendingCleanup = retryable;

                if (isBlocking)
                {
                    _release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                }
            }

            public int ShutdownCount { get; private set; }
            public Action OnShutdown { get; set; }
            public bool HasPendingCleanup { get; private set; }

            public Task Entered => _entered.Task;

            public Task ShutdownAsync(CancellationToken cancellationToken = default)
            {
                ShutdownCount++;
                OnShutdown?.Invoke();
                _entered.TrySetResult(true);

                if (_exception != null && !_allowCleanupRetry)
                {
                    return Task.FromException(_exception);
                }

                HasPendingCleanup = false;
                return _release?.Task ?? Task.CompletedTask;
            }

            public void Complete()
            {
                _release?.TrySetResult(true);
            }

            public void AllowCleanupRetry()
            {
                _allowCleanupRetry = true;
            }

            public bool IsExpectedFailure(AggregateException failure)
            {
                if (failure == null || _exception == null)
                {
                    return false;
                }

                AggregateException flattened = failure.Flatten();
                return flattened.InnerExceptions.Count == 1 && ReferenceEquals(flattened.InnerExceptions[0], _exception);
            }
        }
    }
}
