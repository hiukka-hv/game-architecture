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
        private const string ConfigPath =
            "Assets/Game/Configs/Services/ApplicationUi/" +
            "ConnectivityPresentationConfig.asset";

        [Test]
        public async Task LossAndRecovery_AfterGrace_ShowsBannerThenToast()
        {
            ConnectivityPresentationConfig config =
                AssetDatabase.LoadAssetAtPath<ConnectivityPresentationConfig>(
                    ConfigPath);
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

            gate.Set(
                new ConnectivitySnapshot(
                    ConnectivityState.Online,
                    NetworkConnectionType.LocalAreaNetwork,
                    204));
            Assert.That(
                notifications.Shown[1].Id,
                Is.EqualTo(
                    ConnectivityPresentationCoordinator
                        .RestoredNotificationId));

            await coordinator.ShutdownAsync().AsTask();
            Assert.That(scheduler.ActiveCount, Is.Zero);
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

            public void TriggerOldest()
            {
                _tasks.Find(task => task.IsActive)?.Trigger();
            }

            private sealed class ScheduledTask : IScheduledTask
            {
                private Action _action;
                public bool IsActive => _action != null;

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
