using System;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Platforms.Unity.Bootstrap.Tests
{
    [TestFixture]
    public sealed class UnityInitialSceneReleaseServiceTests
    {
        private static readonly MethodInfo AwakeMethod = typeof(UnityApplicationBootstrap).GetMethod(
            "Awake",
            BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo DontDestroyOnLoadField = typeof(UnityApplicationBootstrap).GetField(
            "dontDestroyOnLoad",
            BindingFlags.Instance | BindingFlags.NonPublic);

        private GameObject _rootObject;
        private UnityApplicationBootstrap _bootstrap;
        private IInitialSceneReleaseService _releaseService;

        [SetUp]
        public void SetUp()
        {
            _rootObject = new GameObject(nameof(UnityInitialSceneReleaseServiceTests));
            _rootObject.AddComponent<TestInstaller>();
            _rootObject.AddComponent<TestStartupOwner>();
            _bootstrap = _rootObject.AddComponent<UnityApplicationBootstrap>();

            DontDestroyOnLoadField.SetValue(_bootstrap, false);
            InvokeAwake(_bootstrap);

            _releaseService = _bootstrap.Application.Services.GetRequiredService<IInitialSceneReleaseService>();
        }

        [TearDown]
        public async Task TearDown()
        {
            try
            {
                if (!ReferenceEquals(_bootstrap, null))
                {
                    await _bootstrap.ShutdownAsync().AsTask();
                    Assert.That(_bootstrap.Application, Is.Null);
                }
            }
            finally
            {
                if (_rootObject != null)
                {
                    UnityEngine.Object.DestroyImmediate(_rootObject);
                }

                _rootObject = null;
                _bootstrap = null;
                _releaseService = null;
            }
        }

        [Test]
        public void IsReleased_WhenInitialSceneIsLoaded_ReturnsFalse()
        {
            Assert.That(_releaseService.IsReleased, Is.False);
        }

        [Test]
        public void ReleaseAsync_WhenCallerIsAlreadyCancelled_DoesNotBeginRelease()
        {
            using (CancellationTokenSource cancellationSource = new CancellationTokenSource())
            {
                cancellationSource.Cancel();

                Assert.Throws<OperationCanceledException>(() => _releaseService.ReleaseAsync(cancellationSource.Token));
            }

            Assert.That(_releaseService.IsReleased, Is.False);
        }

        [Test]
        public void ReleaseAsync_WhenInitialSceneIsActive_RejectsRelease()
        {
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => _releaseService.ReleaseAsync());

            StringAssert.Contains("still the active scene", exception.Message);
            Assert.That(_releaseService.IsReleased, Is.False);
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
            public override void Install(ApplicationBuilder builder, UnityApplicationContext context)
            {
            }
        }

        private sealed class TestStartupOwner : MonoBehaviour, IUnityApplicationStartConsumer
        {
            public void Initialize(IServiceProvider serviceProvider)
            {
            }

            public UniTask StartApplicationAsync(CancellationToken cancellationToken = default)
            {
                return UniTask.CompletedTask;
            }
        }
    }

    [TestFixture]
    public sealed class InitialSceneReleaseOwnershipTests
    {
        [Test]
        public async Task ReleaseAsync_WhenUnloadReenters_SharesPublishedCompletion()
        {
            ControlledRelease release = new ControlledRelease();
            Task reentrant = null;
            release.OnUnload = () => reentrant = release.Service.ReleaseAsync().AsTask();
            Task owner = release.Service.ReleaseAsync().AsTask();

            try
            {
                Assert.That(reentrant, Is.Not.Null);
                Assert.That(reentrant.IsCompleted, Is.False);
                Assert.That(owner.IsCompleted, Is.False);
                Assert.That(release.UnloadCount, Is.EqualTo(1));

                release.Complete();
                await owner;
                await reentrant;
            }
            finally
            {
                release.Complete();
                await ObserveCompletionAsync(owner);
                await ObserveCompletionAsync(reentrant);
            }
        }

        [Test]
        public async Task ReleaseAsync_WhenMultipleCallers_OnlyInitiatesUnloadOnce()
        {
            ControlledRelease release = new ControlledRelease();
            Task first = release.Service.ReleaseAsync().AsTask();
            Task second = release.Service.ReleaseAsync().AsTask();

            try
            {
                Assert.That(first.IsCompleted, Is.False);
                Assert.That(second.IsCompleted, Is.False);
                Assert.That(release.UnloadCount, Is.EqualTo(1));
                Assert.That(release.ValidationCount, Is.EqualTo(1));

                release.Complete();
                await first;
                await second;
                Assert.That(release.Service.IsReleased, Is.True);
            }
            finally
            {
                release.Complete();
                await ObserveCompletionAsync(first);
                await ObserveCompletionAsync(second);
            }
        }

        [Test]
        public async Task ReleaseAsync_WhenOwnerCancelsAfterAdmission_RetainsUnload()
        {
            ControlledRelease release = new ControlledRelease();
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                Task owner = release.Service.ReleaseAsync(source.Token).AsTask();
                try
                {
                    source.Cancel();
                    Assert.That(owner.IsCompleted, Is.False);
                    Assert.That(release.Service.IsReleased, Is.False);

                    release.Complete();
                    await owner;
                    Assert.That(release.Service.IsReleased, Is.True);
                }
                finally
                {
                    release.Complete();
                    await ObserveCompletionAsync(owner);
                }
            }
        }

        [Test]
        public async Task ReleaseAsync_WhenLateCallerAlreadyCancelled_AwaitsCommittedUnload()
        {
            ControlledRelease release = new ControlledRelease();
            Task owner = release.Service.ReleaseAsync().AsTask();
            Task observer = null;
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                try
                {
                    source.Cancel();
                    observer = release.Service.ReleaseAsync(source.Token).AsTask();
                    Assert.That(observer.IsCompleted, Is.False);
                    Assert.That(release.UnloadCount, Is.EqualTo(1));

                    release.Complete();
                    await owner;
                    await observer;
                }
                finally
                {
                    release.Complete();
                    await ObserveCompletionAsync(owner);
                    await ObserveCompletionAsync(observer);
                }
            }
        }

        [Test]
        public async Task ReleaseAsync_WhenPreconditionFails_AllowsLaterAdmission()
        {
            ControlledRelease release = new ControlledRelease();
            InvalidOperationException failure = new InvalidOperationException("release precondition failed");
            release.OnValidate = () => throw failure;

            Assert.That(Assert.Throws<InvalidOperationException>(() => release.Service.ReleaseAsync()), Is.SameAs(failure));
            Assert.That(release.UnloadCount, Is.Zero);
            Assert.That(release.Service.IsReleased, Is.False);

            release.OnValidate = null;
            Task owner = release.Service.ReleaseAsync().AsTask();
            try
            {
                Assert.That(release.ValidationCount, Is.EqualTo(2));
                Assert.That(release.UnloadCount, Is.EqualTo(1));
                release.Complete();
                await owner;
            }
            finally
            {
                release.Complete();
                await ObserveCompletionAsync(owner);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ReleaseAsync_WhenUnloadFails_RetainsTerminalFailure(bool synchronous)
        {
            ControlledRelease release = new ControlledRelease();
            InvalidOperationException failure = new InvalidOperationException("unload failed");
            if (synchronous)
            {
                release.OnUnload = () => throw failure;
            }

            Task first = release.Service.ReleaseAsync().AsTask();
            Task second = release.Service.ReleaseAsync().AsTask();
            try
            {
                if (!synchronous)
                {
                    release.Fail(failure);
                }

                Assert.That(await CaptureFailureAsync(first), Is.SameAs(failure));
                Assert.That(await CaptureFailureAsync(second), Is.SameAs(failure));
                Assert.That(await CaptureFailureAsync(release.Service.ReleaseAsync().AsTask()), Is.SameAs(failure));
                Assert.That(release.UnloadCount, Is.EqualTo(1));
                Assert.That(release.Service.IsReleased, Is.False);
            }
            finally
            {
                release.Complete();
                await ObserveCompletionAsync(first);
                await ObserveCompletionAsync(second);
            }
        }

        [Test]
        public async Task ReleaseAsync_WhenAlreadyReleased_IsIdempotent()
        {
            ControlledRelease release = new ControlledRelease();
            Task owner = release.Service.ReleaseAsync().AsTask();
            try
            {
                release.Complete();
                await owner;
                await release.Service.ReleaseAsync().AsTask();
                await release.Service.ReleaseAsync().AsTask();
                Assert.That(release.Service.IsReleased, Is.True);
                Assert.That(release.UnloadCount, Is.EqualTo(1));
            }
            finally
            {
                release.Complete();
                await ObserveCompletionAsync(owner);
            }
        }

        private static async Task<Exception> CaptureFailureAsync(Task task)
        {
            try
            {
                await task;
            }
            catch (Exception exception)
            {
                return exception;
            }

            return null;
        }

        private static async Task ObserveCompletionAsync(Task task)
        {
            if (task != null)
            {
                await CaptureFailureAsync(task);
            }
        }

        private sealed class ControlledRelease
        {
            private readonly UniTaskCompletionSource _operation = new UniTaskCompletionSource();
            private bool _released;

            public IInitialSceneReleaseService Service { get; }
            public int ValidationCount { get; private set; }
            public int UnloadCount { get; private set; }
            public Action OnValidate { get; set; }
            public Action OnUnload { get; set; }

            public ControlledRelease()
            {
                Type type = typeof(IInitialSceneReleaseService).Assembly.GetType(
                    "UnityArchitect.Platforms.Unity.Bootstrap.UnityInitialSceneReleaseService", true);
                ConstructorInfo constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
                    new[] { typeof(Func<bool>), typeof(Action), typeof(Func<UniTask>) }, null);
                Assert.That(constructor, Is.Not.Null);
                Service = (IInitialSceneReleaseService)constructor.Invoke(new object[]
                {
                    (Func<bool>)(() => _released),
                    (Action)Validate,
                    (Func<UniTask>)Unload
                });
            }

            private void Validate()
            {
                ValidationCount++;
                OnValidate?.Invoke();
            }

            private UniTask Unload()
            {
                UnloadCount++;
                OnUnload?.Invoke();
                return _operation.Task;
            }

            public void Complete()
            {
                if (_operation.Task.Status == UniTaskStatus.Pending)
                {
                    _released = true;
                    _operation.TrySetResult();
                }
            }

            public void Fail(Exception exception)
            {
                _operation.TrySetException(exception);
            }
        }
    }
}
