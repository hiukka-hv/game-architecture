using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityArchitect.Platforms.Unity.Advertising;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Systems.Advertising.Tests
{
    [TestFixture]
    [Timeout(5000)]
    public sealed class UnityAdvertisingScopeTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void Initialize_WhenComponentFails_CleansAttemptedComponentsAndRejectsRetry(
            bool failInHook)
        {
            List<string> calls = new List<string>();
            GameObject root = new GameObject("AdvertisingScopeInitializationTest");
            UnityAdvertisingScope scope = root.AddComponent<UnityAdvertisingScope>();
            StubAdvertisingComponent first = root.AddComponent<StubAdvertisingComponent>();
            StubAdvertisingComponent failing = root.AddComponent<StubAdvertisingComponent>();
            StubAdvertisingComponent untouched = root.AddComponent<StubAdvertisingComponent>();
            first.Configure("first", calls);
            failing.Configure(failInHook ? "failing" : "missing", calls);
            untouched.Configure("untouched", calls);
            InvalidOperationException failure = new InvalidOperationException("initialize failed");
            failing.InitializeException = failInHook ? failure : null;
            StubAdvertisingService service = new StubAdvertisingService("first", "failing", "untouched");
            StubServiceProvider provider = new StubServiceProvider(service);

            try
            {
                InvalidOperationException caught = Assert.Throws<InvalidOperationException>(
                    () => scope.Initialize(provider));
                if (failInHook)
                {
                    Assert.That(caught, Is.SameAs(failure));
                    Assert.That(failing.CapturedLifetime.IsCancellationRequested, Is.True);
                }

                Assert.That(scope.IsInitialized, Is.False);
                Assert.That(scope.ComponentCount, Is.Zero);
                Assert.That(first.IsInitialized, Is.False);
                Assert.That(failing.IsInitialized, Is.False);
                Assert.That(failing.PlacementId, Is.Empty);
                Assert.That(first.CapturedLifetime.IsCancellationRequested, Is.True);
                Assert.That(service.SubscriberCount, Is.Zero);
                Assert.That(first.DisposeCount, Is.EqualTo(1));
                Assert.That(failing.DisposeCount, Is.EqualTo(1));
                Assert.That(untouched.InitializeCount, Is.Zero);
                Assert.That(untouched.DisposeCount, Is.Zero);
                Assert.That(calls, Is.EqualTo(new[] { $"dispose:{failing.ConfiguredId}", "dispose:first" }));
                Assert.Throws<ObjectDisposedException>(() => scope.Initialize(provider));
                Assert.Throws<ObjectDisposedException>(scope.Enter);
                Assert.DoesNotThrow(scope.Dispose);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Initialize_WhenRollbackAlsoFails_PreservesErrorsAndReleasesEarlierComponents()
        {
            List<string> calls = new List<string>();
            GameObject root = new GameObject("AdvertisingScopeInitializationCleanupTest");
            UnityAdvertisingScope scope = root.AddComponent<UnityAdvertisingScope>();
            StubAdvertisingComponent first = root.AddComponent<StubAdvertisingComponent>();
            StubAdvertisingComponent failing = root.AddComponent<StubAdvertisingComponent>();
            first.Configure("first", calls);
            failing.Configure("failing", calls);
            Exception initializationFailure = new InvalidOperationException("initialize failed");
            Exception firstCleanupFailure = new InvalidOperationException("first cleanup failed");
            Exception failingCleanupFailure = new InvalidOperationException("failing cleanup failed");
            first.DisposingException = firstCleanupFailure;
            failing.InitializeException = initializationFailure;
            failing.DisposingException = failingCleanupFailure;
            StubAdvertisingService service = new StubAdvertisingService("first", "failing");

            try
            {
                AggregateException caught = Assert.Throws<AggregateException>(
                    () => scope.Initialize(new StubServiceProvider(service)));
                Assert.That(caught.Flatten().InnerExceptions, Is.EquivalentTo(new[]
                {
                    initializationFailure, firstCleanupFailure, failingCleanupFailure
                }));
                Assert.That(service.SubscriberCount, Is.Zero);
                Assert.That(first.DisposeCount, Is.EqualTo(1));
                Assert.That(failing.DisposeCount, Is.EqualTo(1));
                Assert.That(first.IsInitialized, Is.False);
                Assert.That(failing.IsInitialized, Is.False);
                Assert.DoesNotThrow(scope.Dispose);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Dispose_WhenHooksAndCancellationFail_AttemptsAllCleanupExactlyOnce()
        {
            List<string> calls = new List<string>();
            GameObject root = new GameObject("AdvertisingScopeDisposalTest");
            UnityAdvertisingScope scope = root.AddComponent<UnityAdvertisingScope>();
            StubAdvertisingComponent first = root.AddComponent<StubAdvertisingComponent>();
            StubAdvertisingComponent middle = root.AddComponent<StubAdvertisingComponent>();
            StubAdvertisingComponent last = root.AddComponent<StubAdvertisingComponent>();
            Exception exitFailure = new InvalidOperationException("exit failed");
            Exception disposingFailure = new InvalidOperationException("disposing failed");
            Exception cancellationFailure = new InvalidOperationException("cancellation failed");
            Exception disposedFailure = new InvalidOperationException("disposed failed");
            first.Configure("first", calls, exitException: exitFailure);
            middle.Configure("middle", calls);
            last.Configure("last", calls);
            middle.DisposingException = disposingFailure;
            middle.DisposedException = disposedFailure;
            StubAdvertisingService service = new StubAdvertisingService("first", "middle", "last");
            CancellationTokenRegistration cancellation = default;

            try
            {
                scope.Initialize(new StubServiceProvider(service));
                scope.Enter();
                cancellation = last.CapturedLifetime.Register(() =>
                {
                    scope.Dispose();
                    throw cancellationFailure;
                });
                calls.Clear();

                AggregateException caught = Assert.Throws<AggregateException>(scope.Dispose);
                Assert.That(caught.Flatten().InnerExceptions, Is.EquivalentTo(new[]
                {
                    exitFailure, disposingFailure, cancellationFailure, disposedFailure
                }));
                Assert.That(calls, Is.EqualTo(new[]
                {
                    "exit:last", "exit:middle", "exit:first",
                    "dispose:last", "dispose:middle", "dispose:first"
                }));
                Assert.That(service.SubscriberCount, Is.Zero);
                Assert.That(scope.IsInitialized, Is.False);
                Assert.That(scope.ComponentCount, Is.Zero);
                foreach (StubAdvertisingComponent component in new[] { first, middle, last })
                {
                    Assert.That(component.IsInitialized, Is.False);
                    Assert.That(component.CapturedLifetime.IsCancellationRequested, Is.True);
                    Assert.That(component.DisposeCount, Is.EqualTo(1));
                    Assert.That(component.DisposedCount, Is.EqualTo(1));
                    Assert.That(component.ExitCount, Is.EqualTo(1));
                    Assert.That(component.PlacementId, Is.Empty);
                }

                Assert.DoesNotThrow(scope.Dispose);
                Assert.That(calls.Count, Is.EqualTo(6));
            }
            finally
            {
                cancellation.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [UnityTest]
        public IEnumerator Prepare_WhenDisposedDuringPreload_CancelsAfterLateProviderSuccess()
        {
            return VerifyPreparationCancellation(true, false, false);
        }

        [UnityTest]
        public IEnumerator Prepare_WhenProviderCancelsAfterDisposal_PreservesCancellation()
        {
            return VerifyPreparationCancellation(true, true, false);
        }

        [UnityTest]
        public IEnumerator Prepare_WhenDestroyedWhileWaitingForReadiness_RemovesSubscriptions()
        {
            return VerifyPreparationCancellation(false, false, false);
        }

        [UnityTest]
        public IEnumerator Prepare_WhenReadyCallbackPrecedesDisposal_DoesNotReturnLateSuccess()
        {
            return VerifyPreparationCancellation(false, false, true);
        }

        private static IEnumerator VerifyPreparationCancellation(
            bool pendingPreload,
            bool cancelPreload,
            bool publishReady)
        {
            GameObject root = new GameObject("AdvertisingPreparationCancellationTest");
            UnityAdvertisingScope scope = root.AddComponent<UnityAdvertisingScope>();
            StubAdvertisingComponent component = root.AddComponent<StubAdvertisingComponent>();
            component.Configure("placement", new List<string>());
            // Runtime behaviours do not receive Edit Mode lifecycle callbacks by default.
            // Opt in only these transient instances so DestroyImmediate exercises OnDestroy.
            scope.runInEditMode = true;
            component.runInEditMode = true;
            StubAdvertisingService service = new StubAdvertisingService("placement");
            service.SetAvailability(AdvertisingAvailability.Loading);
            TaskCompletionSource<AdvertisingOperationResult> preload =
                new TaskCompletionSource<AdvertisingOperationResult>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            if (pendingPreload)
            {
                service.PreloadResult = preload.Task;
            }

            try
            {
                scope.Initialize(new StubServiceProvider(service));
                Task<AdvertisingOperationResult> preparation = component.PrepareAsync();
                Assert.That(preparation.IsCompleted, Is.False);
                Assert.That(service.SubscriberCount, Is.EqualTo(2));
                if (publishReady)
                {
                    service.SetAvailability(AdvertisingAvailability.Ready);
                }

                // Destroy while the continuation is still queued on the Unity context.
                if (pendingPreload || publishReady)
                {
                    scope.Dispose();
                }

                UnityEngine.Object.DestroyImmediate(root);
                root = null;
                Assert.That(component.DisposeCount, Is.EqualTo(1), "OnDestroy must release the component once.");
                Assert.That(component.CapturedLifetime.IsCancellationRequested, Is.True);
                if (cancelPreload)
                {
                    preload.TrySetCanceled();
                }
                else
                {
                    preload.TrySetResult(new AdvertisingOperationResult(
                        "placement", AdvertisingOperationStatus.Completed));
                }

                float deadline = Time.realtimeSinceStartup + 3f;
                while (!preparation.IsCompleted && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                }

                Assert.That(preparation.IsCompleted, Is.True, "Preparation did not finish after disposal.");
                Assert.That(preparation.IsCanceled, Is.True, preparation.Exception?.ToString());
                Assert.That(service.SubscriberCount, Is.Zero);
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                // Explicit cleanup also protects the fixture if a lifecycle assertion fails.
                scope.Dispose();
                preload.TrySetCanceled();
                if (root != null)
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void Enter_WhenComponentFails_RollsBackAttemptedComponentsInReverseOrder()
        {
            List<string> calls = new List<string>();
            InvalidOperationException enterFailure =
                new InvalidOperationException("enter failed");
            InvalidOperationException failingRollbackFailure =
                new InvalidOperationException("failing rollback failed");
            InvalidOperationException firstRollbackFailure =
                new InvalidOperationException("first rollback failed");
            GameObject root = new GameObject("AdvertisingScopeEnterTest");
            UnityAdvertisingScope scope =
                root.AddComponent<UnityAdvertisingScope>();
            StubAdvertisingComponent first =
                root.AddComponent<StubAdvertisingComponent>();
            StubAdvertisingComponent middle =
                root.AddComponent<StubAdvertisingComponent>();
            StubAdvertisingComponent failing =
                root.AddComponent<StubAdvertisingComponent>();

            first.Configure(
                "first",
                calls,
                exitException: firstRollbackFailure);
            middle.Configure("middle", calls);
            failing.Configure(
                "failing",
                calls,
                enterException: enterFailure,
                exitException: failingRollbackFailure);

            try
            {
                scope.Initialize(
                    new StubServiceProvider(
                        new StubAdvertisingService(
                            "first",
                            "middle",
                            "failing")));
                AggregateException caught = null;

                try
                {
                    scope.Enter();
                }
                catch (AggregateException exception)
                {
                    caught = exception;
                }

                Assert.That(caught, Is.Not.Null);
                Assert.That(
                    caught.InnerExceptions,
                    Is.EqualTo(
                        new Exception[]
                        {
                            enterFailure,
                            failingRollbackFailure,
                            firstRollbackFailure
                        }));
                Assert.That(
                    calls,
                    Is.EqualTo(
                        new[]
                        {
                            "enter:first",
                            "enter:middle",
                            "enter:failing",
                            "exit:failing",
                            "exit:middle",
                            "exit:first"
                        }));

                scope.Exit();

                Assert.That(first.ExitCount, Is.EqualTo(1));
                Assert.That(middle.ExitCount, Is.EqualTo(1));
                Assert.That(failing.ExitCount, Is.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Enter_AfterComponentFailure_AllowsRetryAndExactOnceExit()
        {
            List<string> calls = new List<string>();
            InvalidOperationException enterFailure =
                new InvalidOperationException("enter failed");
            GameObject root = new GameObject("AdvertisingScopeRetryTest");
            UnityAdvertisingScope scope =
                root.AddComponent<UnityAdvertisingScope>();
            StubAdvertisingComponent first =
                root.AddComponent<StubAdvertisingComponent>();
            StubAdvertisingComponent failing =
                root.AddComponent<StubAdvertisingComponent>();

            first.Configure("first", calls);
            failing.Configure(
                "failing",
                calls,
                enterException: enterFailure,
                enterFailureCount: 1);

            try
            {
                scope.Initialize(
                    new StubServiceProvider(
                        new StubAdvertisingService(
                            "first",
                            "failing")));

                InvalidOperationException caught = Assert.Throws<
                    InvalidOperationException>(scope.Enter);

                Assert.That(caught, Is.SameAs(enterFailure));

                scope.Enter();
                scope.Exit();
                scope.Exit();

                Assert.That(
                    calls,
                    Is.EqualTo(
                        new[]
                        {
                            "enter:first",
                            "enter:failing",
                            "exit:failing",
                            "exit:first",
                            "enter:first",
                            "enter:failing",
                            "exit:failing",
                            "exit:first"
                        }));
                Assert.That(first.EnterCount, Is.EqualTo(2));
                Assert.That(failing.EnterCount, Is.EqualTo(2));
                Assert.That(first.ExitCount, Is.EqualTo(2));
                Assert.That(failing.ExitCount, Is.EqualTo(2));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private sealed class StubAdvertisingComponent :
            UnityAdvertisingComponent
        {
            private string _id;
            private List<string> _calls;
            private Exception _enterException;
            private Exception _exitException;
            private int _enterFailureCount;

            public int EnterCount { get; private set; }

            public int ExitCount { get; private set; }

            public int InitializeCount { get; private set; }
            public int DisposeCount { get; private set; }
            public int DisposedCount { get; private set; }
            public string ConfiguredId => _id;
            public CancellationToken CapturedLifetime { get; private set; }
            public Exception InitializeException { get; set; }
            public Exception DisposingException { get; set; }
            public Exception DisposedException { get; set; }

            public Task<AdvertisingOperationResult> PrepareAsync()
            {
                return PreparePlacementAsync();
            }

            protected override void OnInitialized()
            {
                InitializeCount++;
                CapturedLifetime = LifetimeToken;
                if (InitializeException != null)
                {
                    throw InitializeException;
                }
            }

            protected override void OnDisposing()
            {
                DisposeCount++;
                _calls?.Add($"dispose:{_id}");
                if (DisposingException != null)
                {
                    throw DisposingException;
                }
            }

            protected override void OnDisposed()
            {
                DisposedCount++;
                if (DisposedException != null)
                {
                    throw DisposedException;
                }
            }

            protected override string ConfiguredPlacementId => _id;

            protected override AdvertisingBehavior RequiredBehavior =>
                AdvertisingBehavior.Display;

            protected override string RequiredFormatKey => "banner";

            public void Configure(
                string id,
                List<string> calls,
                Exception enterException = null,
                Exception exitException = null,
                int enterFailureCount = int.MaxValue)
            {
                _id = id;
                _calls = calls;
                _enterException = enterException;
                _exitException = exitException;
                _enterFailureCount = enterException == null
                    ? 0
                    : enterFailureCount;
            }

            protected override void OnRuntimeActivated()
            {
                EnterCount++;
                _calls.Add($"enter:{_id}");

                if (_enterException != null && _enterFailureCount > 0)
                {
                    _enterFailureCount--;
                    throw _enterException;
                }
            }

            protected override void OnRuntimeDeactivated()
            {
                ExitCount++;
                _calls.Add($"exit:{_id}");

                if (_exitException != null)
                {
                    throw _exitException;
                }
            }
        }

        private sealed class StubServiceProvider : IServiceProvider
        {
            private readonly IAdvertisingService _service;

            public StubServiceProvider(IAdvertisingService service)
            {
                _service = service;
            }

            public object GetService(Type serviceType)
            {
                return serviceType == typeof(IAdvertisingService)
                    ? _service
                    : null;
            }
        }

        [UnityTest]
        public IEnumerator DisplayView_WhenHideFollowsPendingShow_ReconcilesLastIntent()
        {
            GameObject root = new GameObject("DisplayViewIntentTest");
            UnityAdvertisingScope scope = root.AddComponent<UnityAdvertisingScope>();
            UnityAdvertisingView view = root.AddComponent<UnityAdvertisingView>();
            var field = typeof(UnityAdvertisingView).GetField("placementId",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            field.SetValue(view, "banner");
            var service = new StubAdvertisingService("banner");
            var show = new TaskCompletionSource<AdvertisingOperationResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            service.ShowDisplayResult = show.Task;
            try
            {
                scope.Initialize(new StubServiceProvider(service));
                scope.Enter();
                service.DisplayCalls.Clear();

                view.Show();
                view.Hide();
                Assert.That(service.DisplayCalls, Is.EqualTo(new[] { "show" }));

                show.TrySetResult(new AdvertisingOperationResult("banner", AdvertisingOperationStatus.Completed));
                while (service.DisplayCalls.Count < 2)
                {
                    yield return null;
                }
                Assert.That(service.DisplayCalls, Is.EqualTo(new[] { "show", "hide" }));
            }
            finally
            {
                show.TrySetResult(new AdvertisingOperationResult("banner", AdvertisingOperationStatus.Completed));
                scope.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [UnityTest]
        public IEnumerator DisplayView_WhenDisposedDuringShow_DestroysAfterPendingShow()
        {
            GameObject root = new GameObject("DisplayViewDisposalTest");
            UnityAdvertisingScope scope = root.AddComponent<UnityAdvertisingScope>();
            UnityAdvertisingView view = root.AddComponent<UnityAdvertisingView>();
            var field = typeof(UnityAdvertisingView).GetField("placementId",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            field.SetValue(view, "banner");
            var service = new StubAdvertisingService("banner");
            var show = new TaskCompletionSource<AdvertisingOperationResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            service.ShowDisplayResult = show.Task;
            try
            {
                scope.Initialize(new StubServiceProvider(service));
                scope.Enter();
                service.DisplayCalls.Clear();

                view.Show();
                scope.Dispose();
                Assert.That(service.DisplayCalls, Is.EqualTo(new[] { "show" }));

                show.TrySetResult(new AdvertisingOperationResult("banner", AdvertisingOperationStatus.Completed));
                while (service.DisplayCalls.Count < 2)
                {
                    yield return null;
                }
                Assert.That(service.DisplayCalls, Is.EqualTo(new[] { "show", "destroy" }));
            }
            finally
            {
                show.TrySetResult(new AdvertisingOperationResult("banner", AdvertisingOperationStatus.Completed));
                scope.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private sealed class StubAdvertisingService : IAdvertisingService
        {
            private Action<AdvertisingServiceSnapshot> _changed;
            private readonly string[] _placementIds;

            public AdvertisingServiceSnapshot Current { get; private set; }
            public int SubscriberCount => _changed?.GetInvocationList().Length ?? 0;
            public Task<AdvertisingOperationResult> PreloadResult { get; set; }
            public Task<AdvertisingOperationResult> ShowDisplayResult { get; set; }
            public List<string> DisplayCalls { get; } = new List<string>();

            public event Action<AdvertisingServiceSnapshot> Changed
            {
                add { _changed += value; }
                remove { _changed -= value; }
            }

            public event Action<AdvertisingShowResult> ShowCompleted
            {
                add { }
                remove { }
            }

            public event Action<AdvertisingImpression> ImpressionRecorded
            {
                add { }
                remove { }
            }

            public event Action<AdvertisingClick> ClickRecorded
            {
                add { }
                remove { }
            }

            public event Action<AdvertisingRevenue> RevenuePaid
            {
                add { }
                remove { }
            }

            public event Action<AdvertisingFailure> FailureReported
            {
                add { }
                remove { }
            }

            public StubAdvertisingService(params string[] placementIds)
            {
                _placementIds = placementIds;
                SetAvailability(AdvertisingAvailability.Ready);
            }

            public void SetAvailability(AdvertisingAvailability availability)
            {
                AdvertisingPlacementSnapshot[] placements =
                    new AdvertisingPlacementSnapshot[_placementIds.Length];

                for (int index = 0; index < _placementIds.Length; index++)
                {
                    placements[index] = new AdvertisingPlacementSnapshot(
                        _placementIds[index],
                        "banner",
                        AdvertisingBehavior.Display,
                        availability,
                        false);
                }

                Current = new AdvertisingServiceSnapshot(
                    AdvertisingServiceState.Ready,
                    AdvertisingConsentStatus.Obtained,
                    true,
                    false,
                    placements);
                _changed?.Invoke(Current);
            }

            public Task InitializeAsync(
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }

            public AdvertisingAccessDecision CanShow(string placementId)
            {
                return new AdvertisingAccessDecision(true);
            }

            public bool IsRemoved(string placementId)
            {
                return false;
            }

            public void SetRemoved(string placementId, bool removed)
            {
            }

            public Task<AdvertisingOperationResult> PreloadAsync(
                string placementId,
                CancellationToken cancellationToken = default)
            {
                return PreloadResult ?? Operation(placementId);
            }

            public Task<AdvertisingShowResult> ShowAsync(
                string placementId,
                CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException();
            }

            public Task<AdvertisingOperationResult> ShowDisplayAsync(
                string placementId,
                CancellationToken cancellationToken = default)
            {
                DisplayCalls.Add("show");
                return ShowDisplayResult ?? Operation(placementId);
            }

            public Task<AdvertisingOperationResult> SetDisplayVisibleAsync(
                string placementId,
                bool visible,
                CancellationToken cancellationToken = default)
            {
                DisplayCalls.Add(visible ? "show" : "hide");
                return Operation(placementId);
            }

            public Task<AdvertisingOperationResult> UpdateNativeOverlayAsync(
                AdvertisingNativeOverlayRequest request,
                CancellationToken cancellationToken = default)
            {
                return Operation(request?.PlacementId);
            }

            public Task<AdvertisingOperationResult> DestroyDisplayAsync(
                string placementId,
                CancellationToken cancellationToken = default)
            {
                DisplayCalls.Add("destroy");
                return Operation(placementId);
            }

            private static Task<AdvertisingOperationResult> Operation(
                string placementId)
            {
                return Task.FromResult(
                    new AdvertisingOperationResult(
                        placementId,
                        AdvertisingOperationStatus.Completed));
            }
        }
    }
}
