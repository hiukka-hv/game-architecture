using System;
using System.Collections.Generic;
using Game.Persistent.ApplicationUi.InAppNotifications;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Systems.Scheduling;

namespace Game.Tests.Persistent.ApplicationUi
{
    public sealed class InAppNotificationServiceTests
    {
        private InAppNotificationConfig _config;
        private RecordingScheduler _scheduler;
        private InAppNotificationService _service;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<InAppNotificationConfig>();
            _scheduler = new RecordingScheduler();
            _service = new InAppNotificationService(_config, _scheduler);
        }

        [TearDown]
        public void TearDown()
        {
            _service.Dispose();
            UnityEngine.Object.DestroyImmediate(_config);
        }

        [Test]
        public void Show_WhenBannerIdRepeats_UpdatesExistingBanner()
        {
            InAppNotificationId id = new InAppNotificationId("system.notice");

            _service.Show(CreateBanner(id, InAppNotificationSeverity.Info));
            _service.Show(CreateBanner(id, InAppNotificationSeverity.Error));

            Assert.That(_service.VisibleBanners, Has.Count.EqualTo(1));
            Assert.That(_service.VisibleBanners[0].Id, Is.EqualTo(id));
            Assert.That(
                _service.VisibleBanners[0].Severity,
                Is.EqualTo(InAppNotificationSeverity.Error));
        }

        [Test]
        public void Show_WhenBannerCapacityIsReached_ShowsHighestPriority()
        {
            InAppNotificationId infoId =
                new InAppNotificationId("system.info");
            InAppNotificationId warningId =
                new InAppNotificationId("system.warning");
            InAppNotificationId errorId =
                new InAppNotificationId("system.error");

            _service.Show(CreateBanner(infoId, InAppNotificationSeverity.Info));
            _service.Show(
                CreateBanner(warningId, InAppNotificationSeverity.Warning));
            _service.Show(
                CreateBanner(errorId, InAppNotificationSeverity.Error));

            Assert.That(
                RequestIds(_service.VisibleBanners),
                Is.EqualTo(new[] { errorId, warningId }));
            Assert.That(_service.IsVisible(infoId), Is.False);
        }

        [Test]
        public void Show_WhenToastCapacityIsAvailable_DisplaysConcurrently()
        {
            InAppNotificationId first = new InAppNotificationId("toast.first");
            InAppNotificationId second = new InAppNotificationId("toast.second");
            InAppNotificationId third = new InAppNotificationId("toast.third");

            _service.Show(CreateToast(first));
            _service.Show(CreateToast(second));
            _service.Show(CreateToast(third));

            Assert.That(
                RequestIds(_service.VisibleToasts),
                Is.EqualTo(new[] { first, second, third }));
            Assert.That(_scheduler.ActiveCount, Is.EqualTo(3));
        }

        [Test]
        public void ToastTimeout_WhenQueueContainsToast_PromotesOldest()
        {
            InAppNotificationId first = new InAppNotificationId("toast.first");
            InAppNotificationId second = new InAppNotificationId("toast.second");
            InAppNotificationId third = new InAppNotificationId("toast.third");
            InAppNotificationId fourth = new InAppNotificationId("toast.fourth");

            _service.Show(CreateToast(first));
            _service.Show(CreateToast(second));
            _service.Show(CreateToast(third));
            _service.Show(CreateToast(fourth));

            Assert.That(_service.IsVisible(fourth), Is.False);
            _scheduler.TriggerOldest();

            Assert.That(
                RequestIds(_service.VisibleToasts),
                Is.EqualTo(new[] { second, third, fourth }));
            Assert.That(_service.IsVisible(fourth), Is.True);
        }

        [Test]
        public void Request_WhenArgumentArrayChanges_PreservesImmutableSnapshot()
        {
            object[] arguments = { 7 };
            InAppNotificationRequest request = new InAppNotificationRequest(
                new InAppNotificationId("system.arguments"),
                "ui.system.network.no_connection",
                InAppNotificationSeverity.Info,
                InAppNotificationLifetime.UntilDismissed,
                arguments);

            arguments[0] = 9;

            Assert.That(request.Arguments[0], Is.EqualTo(7));
            Assert.That(request.Arguments, Is.Not.InstanceOf<object[]>());
        }

        [Test]
        public void Dismiss_WhenVisibleToastMatches_NotifiesOnceAndPromotes()
        {
            InAppNotificationId first = new InAppNotificationId("toast.first");
            InAppNotificationId queued = new InAppNotificationId("toast.queued");
            int changes = 0;
            _service.Changed += () => changes++;
            _service.Show(CreateToast(first));
            _service.Show(CreateToast(new InAppNotificationId("toast.second")));
            _service.Show(CreateToast(new InAppNotificationId("toast.third")));
            _service.Show(CreateToast(queued));
            changes = 0;

            bool dismissed = _service.Dismiss(first);

            Assert.That(dismissed, Is.True);
            Assert.That(changes, Is.EqualTo(1));
            Assert.That(_service.IsVisible(first), Is.False);
            Assert.That(_service.IsVisible(queued), Is.True);
        }

        [Test]
        public void Handle_WhenNotificationIsCurrent_DismissesOnlyOnce()
        {
            InAppNotificationId id = new InAppNotificationId("toast.handle");
            IInAppNotificationHandle handle = _service.Show(CreateToast(id));

            bool firstDismiss = handle.Dismiss();
            bool secondDismiss = handle.Dismiss();

            Assert.That(firstDismiss, Is.True);
            Assert.That(secondDismiss, Is.False);
            Assert.That(_service.IsVisible(id), Is.False);
        }

        [Test]
        public void Handle_WhenSameIdIsReissued_DoesNotDismissNewIssuance()
        {
            InAppNotificationId id = new InAppNotificationId("toast.reissued");
            IInAppNotificationHandle previous =
                _service.Show(CreateToast(id));
            IInAppNotificationHandle current =
                _service.Show(CreateToast(id));

            bool previousDismissed = previous.Dismiss();

            Assert.That(previousDismissed, Is.False);
            Assert.That(_service.IsVisible(id), Is.True);
            Assert.That(current.Dismiss(), Is.True);
            Assert.That(_service.IsVisible(id), Is.False);
        }

        [Test]
        public void Handle_WhenToastAlreadyExpired_IsIdempotent()
        {
            InAppNotificationId id = new InAppNotificationId("toast.expired");
            IInAppNotificationHandle handle = _service.Show(CreateToast(id));

            _scheduler.TriggerOldest();

            Assert.That(handle.Dismiss(), Is.False);
            Assert.That(_service.IsVisible(id), Is.False);
        }

        [Test]
        public void ToastTimeout_WhenOldCallbackWasAlreadyQueued_DoesNotExpireReissuedToast()
        {
            InAppNotificationId id = new InAppNotificationId("toast.reissued");
            _service.Show(CreateToast(id));
            Action stale = _scheduler.CaptureOldest();
            _service.Show(CreateToast(id));
            stale();
            Assert.That(_service.IsVisible(id), Is.True);
            _scheduler.TriggerOldest();
            Assert.That(_service.IsVisible(id), Is.False);
        }

        private static InAppNotificationRequest CreateBanner(
            InAppNotificationId id,
            InAppNotificationSeverity severity)
        {
            return new InAppNotificationRequest(
                id,
                "ui.system.network.no_connection",
                severity,
                InAppNotificationLifetime.UntilDismissed);
        }

        private static InAppNotificationRequest CreateToast(
            InAppNotificationId id)
        {
            return new InAppNotificationRequest(
                id,
                "ui.system.network.no_connection",
                InAppNotificationSeverity.Info,
                InAppNotificationLifetime.Transient);
        }

        private static InAppNotificationId[] RequestIds(
            IReadOnlyList<InAppNotificationRequest> requests)
        {
            InAppNotificationId[] ids =
                new InAppNotificationId[requests.Count];
            for (int index = 0; index < requests.Count; index++)
            {
                ids[index] = requests[index].Id;
            }

            return ids;
        }

        private sealed class RecordingScheduler : IScheduler
        {
            private readonly List<ScheduledTask> _tasks =
                new List<ScheduledTask>();

            public int ActiveCount =>
                _tasks.FindAll(task => task.IsActive).Count;

            public int ScheduledCount => ActiveCount;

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

            public Action CaptureOldest() => _tasks.Find(candidate => candidate.IsActive).Callback;

            public void TriggerOldest()
            {
                ScheduledTask task =
                    _tasks.Find(candidate => candidate.IsActive);
                Assert.That(task, Is.Not.Null);
                task.Trigger();
            }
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
