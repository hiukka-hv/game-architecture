using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Advertising;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Systems.Advertising.Tests
{
    [TestFixture]
    [Timeout(5000)]
    public sealed class UnityAdvertisingScopeTests
    {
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

        private sealed class StubAdvertisingService : IAdvertisingService
        {
            public AdvertisingServiceSnapshot Current { get; }

            public event Action<AdvertisingServiceSnapshot> Changed
            {
                add { }
                remove { }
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
                AdvertisingPlacementSnapshot[] placements =
                    new AdvertisingPlacementSnapshot[placementIds.Length];

                for (int index = 0; index < placementIds.Length; index++)
                {
                    placements[index] = new AdvertisingPlacementSnapshot(
                        placementIds[index],
                        "banner",
                        AdvertisingBehavior.Display,
                        AdvertisingAvailability.Ready,
                        false);
                }

                Current = new AdvertisingServiceSnapshot(
                    AdvertisingServiceState.Ready,
                    AdvertisingConsentStatus.Obtained,
                    true,
                    false,
                    placements);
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
                return Operation(placementId);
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
                return Operation(placementId);
            }

            public Task<AdvertisingOperationResult> SetDisplayVisibleAsync(
                string placementId,
                bool visible,
                CancellationToken cancellationToken = default)
            {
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
