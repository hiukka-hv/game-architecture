using System;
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

            _service.Show(Create(id, InAppNotificationSeverity.Info));
            _service.Show(Create(id, InAppNotificationSeverity.Error));

            Assert.That(_service.CurrentBanner.Id, Is.EqualTo(id));
            Assert.That(
                _service.CurrentBanner.Severity,
                Is.EqualTo(InAppNotificationSeverity.Error));
        }

        [Test]
        public void Show_WhenMultipleBanners_SelectsHighestSeverityThenLatest()
        {
            InAppNotificationId warningId =
                new InAppNotificationId("system.warning");
            InAppNotificationId infoId =
                new InAppNotificationId("system.info");

            _service.Show(Create(warningId, InAppNotificationSeverity.Warning));
            _service.Show(Create(infoId, InAppNotificationSeverity.Info));

            Assert.That(_service.CurrentBanner.Id, Is.EqualTo(warningId));
        }

        [Test]
        public void ToastTimeout_WhenQueueContainsToast_AdvancesFifo()
        {
            InAppNotificationId first = new InAppNotificationId("toast.first");
            InAppNotificationId second = new InAppNotificationId("toast.second");

            _service.Show(CreateToast(first));
            _service.Show(CreateToast(second));

            Assert.That(_service.CurrentToast.Id, Is.EqualTo(first));
            Assert.That(_service.IsVisible(first), Is.True);
            Assert.That(_service.IsVisible(second), Is.False);

            _scheduler.TriggerLatest();

            Assert.That(_service.CurrentToast.Id, Is.EqualTo(second));
            Assert.That(_service.IsVisible(second), Is.True);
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
        public void Dismiss_WhenCurrentToastMatches_NotifiesOnce()
        {
            InAppNotificationId id = new InAppNotificationId("toast.dismiss");
            int changes = 0;
            _service.Changed += () => changes++;
            _service.Show(CreateToast(id));
            changes = 0;

            bool dismissed = _service.Dismiss(id);

            Assert.That(dismissed, Is.True);
            Assert.That(changes, Is.EqualTo(1));
            Assert.That(_service.CurrentToast, Is.Null);
        }

        private static InAppNotificationRequest Create(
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

        private sealed class RecordingScheduler : IScheduler
        {
            private Action _latest;

            public int ScheduledCount => _latest == null ? 0 : 1;

            public IScheduledTask Schedule(
                TimeSpan delay,
                Action action,
                ScheduleTimeMode timeMode = ScheduleTimeMode.Unscaled)
            {
                _latest = action;
                return new ScheduledTask(() => _latest = null);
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

            public void TriggerLatest()
            {
                Action callback = _latest;
                _latest = null;
                callback?.Invoke();
            }
        }

        private sealed class ScheduledTask : IScheduledTask
        {
            private Action _cancel;

            public bool IsActive => _cancel != null;

            public ScheduledTask(Action cancel)
            {
                _cancel = cancel;
            }

            public void Dispose()
            {
                Action cancel = _cancel;
                _cancel = null;
                cancel?.Invoke();
            }
        }
    }
}
