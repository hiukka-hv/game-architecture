using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Persistent.ApplicationUi.InAppNotifications;
using Game.Persistent.Network;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Network;
using UnityArchitect.Systems.Scheduling;

namespace Game.Tests.Persistent.ApplicationUi
{
    public sealed class ConnectivityPresentationCoordinatorTests
    {
        private readonly List<UnityEngine.Object> _temporaryAssets =
            new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int index = _temporaryAssets.Count - 1;
                 index >= 0;
                 index--)
            {
                UnityEngine.Object.DestroyImmediate(
                    _temporaryAssets[index]);
            }

            _temporaryAssets.Clear();
        }

        [Test]
        public async Task PreferredLossAndRecovery_ShowsRepeatableToasts()
        {
            ConnectivityPresentationConfig config =
                CreateConfig(
                    ConnectivityAccessPolicy.AccessMode.OnlinePreferred);
            RecordingNotifications notifications =
                new RecordingNotifications();
            RecordingScheduler scheduler = new RecordingScheduler();
            MutableGate gate = new MutableGate(
                new ConnectivitySnapshot(
                    ConnectivityState.Online,
                    NetworkConnectionType.LocalAreaNetwork));
            ConnectivityPresentationCoordinator coordinator =
                new ConnectivityPresentationCoordinator(
                    notifications,
                    gate,
                    scheduler,
                    config);

            await coordinator.InitializeAsync().AsTask();
            gate.Set(
                new ConnectivitySnapshot(
                    ConnectivityState.ServiceUnavailable,
                    NetworkConnectionType.LocalAreaNetwork,
                    503));

            Assert.That(notifications.Shown, Is.Empty);
            scheduler.TriggerOldest();
            Assert.That(
                notifications.Shown[0].Id,
                Is.EqualTo(
                    ConnectivityPresentationCoordinator
                        .UnavailableNotificationId));
            Assert.That(
                notifications.Shown[0].Lifetime,
                Is.EqualTo(InAppNotificationLifetime.Transient));

            scheduler.TriggerOldest();
            Assert.That(notifications.Shown, Has.Count.EqualTo(2));
            Assert.That(
                notifications.Shown[1].Id,
                Is.EqualTo(
                    ConnectivityPresentationCoordinator
                        .UnavailableNotificationId));

            gate.Set(
                new ConnectivitySnapshot(
                    ConnectivityState.Online,
                    NetworkConnectionType.LocalAreaNetwork,
                    204));
            Assert.That(
                notifications.Shown[2].Id,
                Is.EqualTo(
                    ConnectivityPresentationCoordinator
                        .RestoredNotificationId));

            await coordinator.ShutdownAsync().AsTask();
            Assert.That(scheduler.ActiveCount, Is.Zero);
        }

        [Test]
        public async Task RequiredLossAndRecovery_LeavesBlockingUiToRequirement()
        {
            ConnectivityPresentationConfig config =
                CreateConfig(
                    ConnectivityAccessPolicy.AccessMode.OnlineRequired);
            RecordingNotifications notifications =
                new RecordingNotifications();
            RecordingScheduler scheduler = new RecordingScheduler();
            MutableGate gate = new MutableGate(
                new ConnectivitySnapshot(
                    ConnectivityState.Online,
                    NetworkConnectionType.LocalAreaNetwork));
            ConnectivityPresentationCoordinator coordinator =
                new ConnectivityPresentationCoordinator(
                    notifications,
                    gate,
                    scheduler,
                    config);

            await coordinator.InitializeAsync().AsTask();
            gate.Set(
                new ConnectivitySnapshot(
                    ConnectivityState.ServiceUnavailable,
                    NetworkConnectionType.LocalAreaNetwork,
                    503));

            Assert.That(notifications.Shown, Is.Empty);
            Assert.That(scheduler.ActiveCount, Is.Zero);

            gate.Set(
                new ConnectivitySnapshot(
                    ConnectivityState.Online,
                    NetworkConnectionType.LocalAreaNetwork,
                    204));
            Assert.That(notifications.Shown, Has.Count.EqualTo(1));
            Assert.That(
                notifications.Shown[0].Id,
                Is.EqualTo(
                    ConnectivityPresentationCoordinator
                        .RestoredNotificationId));

            await coordinator.ShutdownAsync().AsTask();
        }

        [Test]
        public async Task PreferredLoss_RecoversDuringGrace_ShowsNoToast()
        {
            ConnectivityPresentationConfig config =
                CreateConfig(
                    ConnectivityAccessPolicy.AccessMode.OnlinePreferred);
            RecordingNotifications notifications =
                new RecordingNotifications();
            RecordingScheduler scheduler = new RecordingScheduler();
            MutableGate gate = new MutableGate(
                new ConnectivitySnapshot(
                    ConnectivityState.Online,
                    NetworkConnectionType.LocalAreaNetwork));
            ConnectivityPresentationCoordinator coordinator =
                new ConnectivityPresentationCoordinator(
                    notifications,
                    gate,
                    scheduler,
                    config);

            await coordinator.InitializeAsync().AsTask();
            gate.Set(
                new ConnectivitySnapshot(
                    ConnectivityState.ServiceUnavailable,
                    NetworkConnectionType.LocalAreaNetwork,
                    503));
            gate.Set(
                new ConnectivitySnapshot(
                    ConnectivityState.Online,
                    NetworkConnectionType.LocalAreaNetwork,
                    204));

            Assert.That(notifications.Shown, Is.Empty);
            Assert.That(scheduler.ActiveCount, Is.Zero);
            await coordinator.ShutdownAsync().AsTask();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task GraceCallback_WhenCanceled_DoesNotShowStaleToast(bool shutdown)
        {
            ConnectivityPresentationConfig config = CreateConfig(ConnectivityAccessPolicy.AccessMode.OnlinePreferred);
            RecordingNotifications notifications = new RecordingNotifications();
            RecordingScheduler scheduler = new RecordingScheduler();
            MutableGate gate = new MutableGate(new ConnectivitySnapshot(ConnectivityState.Online, NetworkConnectionType.LocalAreaNetwork));
            ConnectivityPresentationCoordinator coordinator = new ConnectivityPresentationCoordinator(notifications, gate, scheduler, config);
            await coordinator.InitializeAsync().AsTask();
            try
            {
                gate.Set(new ConnectivitySnapshot(ConnectivityState.ServiceUnavailable, NetworkConnectionType.LocalAreaNetwork, 503));
                Action stale = scheduler.CaptureOldest();
                if (shutdown)
                {
                    await coordinator.ShutdownAsync().AsTask();
                }
                else
                {
                    gate.Set(new ConnectivitySnapshot(ConnectivityState.Online, NetworkConnectionType.LocalAreaNetwork));
                }

                stale();
                Assert.That(notifications.Shown, Is.Empty);
                Assert.That(scheduler.ActiveCount, Is.Zero);
            }
            finally
            {
                await coordinator.ShutdownAsync().AsTask();
            }
        }

        private ConnectivityPresentationConfig CreateConfig(
            ConnectivityAccessPolicy.AccessMode accessMode)
        {
            ConnectivityAccessPolicy policy = ScriptableObject
                .CreateInstance<ConnectivityAccessPolicy>();
            _temporaryAssets.Add(policy);
            SerializedObject policyObject = new SerializedObject(policy);
            policyObject.FindProperty("accessMode").enumValueIndex =
                (int)accessMode;
            policyObject.FindProperty("validationMode").enumValueIndex =
                (int)ConnectivityAccessPolicy.ValidationMode.ActiveProbe;
            policyObject.ApplyModifiedPropertiesWithoutUndo();

            ConnectivityPresentationConfig config = ScriptableObject
                .CreateInstance<ConnectivityPresentationConfig>();
            _temporaryAssets.Add(config);
            SerializedObject configObject = new SerializedObject(config);
            configObject.FindProperty("accessPolicy").objectReferenceValue =
                policy;
            configObject.FindProperty("lossGraceSeconds").floatValue = 1f;
            configObject.FindProperty("showRecoveryToast").boolValue = true;
            configObject.FindProperty("preferredReminderIntervalSeconds")
                .floatValue = 10f;
            configObject.FindProperty("unavailableMessageKey").stringValue =
                "ui.system.network.no_connection";
            configObject.FindProperty("restoredMessageKey").stringValue =
                "ui.system.network.restored";
            configObject.FindProperty("requiredTitleKey").stringValue =
                "ui.system.network.required.title";
            configObject.FindProperty("requiredMessageKey").stringValue =
                "ui.system.network.required.message";
            configObject.FindProperty("retryActionKey").stringValue =
                "ui.system.network.retry";
            configObject.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private sealed class MutableGate : IConnectivityGate
        {
            public ConnectivitySnapshot Current { get; private set; }

            public event Action<ConnectivitySnapshot> Changed;

            public MutableGate(ConnectivitySnapshot current)
            {
                Current = current;
            }

            public IConnectivityGate.AccessResult Evaluate(
                ConnectivityAccessPolicy policy,
                ConnectivitySnapshot snapshot)
            {
                IConnectivityGate.AccessDecision decision = snapshot.IsOnline
                    ? IConnectivityGate.AccessDecision.Allowed
                    : policy.Access ==
                        ConnectivityAccessPolicy.AccessMode.OnlineRequired
                        ? IConnectivityGate.AccessDecision.Blocked
                        : IConnectivityGate.AccessDecision.Degraded;
                return new IConnectivityGate.AccessResult(decision, snapshot);
            }

            public Task<IConnectivityGate.AccessResult> EvaluateAsync(
                ConnectivityAccessPolicy policy,
                CancellationToken cancellationToken = default)
            {
                return Task.FromResult(Evaluate(policy, Current));
            }

            public void Set(ConnectivitySnapshot snapshot)
            {
                Current = snapshot;
                Changed?.Invoke(snapshot);
            }
        }

        private sealed class RecordingNotifications : IInAppNotificationService
        {
            public List<InAppNotificationRequest> Shown { get; } =
                new List<InAppNotificationRequest>();

            public IInAppNotificationHandle Show(
                InAppNotificationRequest request)
            {
                Shown.Add(request);
                return new Handle(request.Id);
            }

            public bool Dismiss(InAppNotificationId id) => true;

            public bool IsVisible(InAppNotificationId id) => false;

            private sealed class Handle : IInAppNotificationHandle
            {
                public InAppNotificationId Id { get; }

                public Handle(InAppNotificationId id)
                {
                    Id = id;
                }

                public bool Dismiss() => true;

                public void Dispose()
                {
                }
            }
        }

        private sealed class RecordingScheduler : IScheduler
        {
            private readonly List<ScheduledTask> _tasks =
                new List<ScheduledTask>();

            public int ScheduledCount => ActiveCount;
            public int ActiveCount =>
                _tasks.FindAll(task => task.IsActive).Count;

            public IScheduledTask Schedule(
                TimeSpan delay,
                Action action,
                ScheduleTimeMode timeMode = ScheduleTimeMode.Unscaled)
            {
                ScheduledTask task = new ScheduledTask(action);
                _tasks.Add(task);
                return task;
            }

            public IScheduledTask ScheduleRepeating(
                TimeSpan initialDelay,
                TimeSpan interval,
                Action action,
                ScheduleTimeMode timeMode = ScheduleTimeMode.Unscaled,
                ScheduledCallbackFailurePolicy failurePolicy =
                    ScheduledCallbackFailurePolicy.CancelTask)
            {
                throw new NotSupportedException();
            }

            public Action CaptureOldest() => _tasks.Find(task => task.IsActive).Callback;

            public void TriggerOldest()
            {
                _tasks.Find(task => task.IsActive)?.Trigger();
            }

            private sealed class ScheduledTask : IScheduledTask
            {
                private Action _action;
                public bool IsActive => _action != null;
                public Action Callback => _action;

                public ScheduledTask(Action action)
                {
                    _action = action;
                }

                public void Trigger()
                {
                    Action action = _action;
                    _action = null;
                    action?.Invoke();
                }

                public void Dispose()
                {
                    _action = null;
                }
            }
        }
    }
}
