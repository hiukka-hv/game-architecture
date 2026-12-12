using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Game.Settings;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Systems.LocalNotifications;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;

namespace Game.Tests
{
    public sealed class NotificationSettingsPresenterTests
    {
        private const string ReminderId = "settings.daily_engagement";

        private SettingsNotificationConfig _config;

        [SetUp]
        public void SetUp()
        {
            _config =
                ScriptableObject.CreateInstance<SettingsNotificationConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_config != null)
            {
                UnityEngine.Object.DestroyImmediate(_config);
                _config = null;
            }
        }

        [Test]
        public async Task Activate_LoadsOwnedStateWithoutRequestingPermission()
        {
            RecordingNotificationSettingsView view =
                new RecordingNotificationSettingsView();
            RecordingLocalNotificationService notifications =
                new RecordingLocalNotificationService
                {
                    Authorization =
                        LocalNotificationAuthorizationStatus.NotDetermined
                };
            NotificationSettingsPresenter presenter = CreatePresenter(
                view,
                notifications);

            presenter.Initialize();
            presenter.Activate();
            await WaitUntilAsync(() => view.IsInteractable);

            Assert.That(notifications.InitializeCount, Is.EqualTo(1));
            Assert.That(notifications.IsOwnedCount, Is.EqualTo(1));
            Assert.That(notifications.RefreshAuthorizationCount, Is.Zero);
            Assert.That(notifications.RequestAuthorizationCount, Is.Zero);
            Assert.That(view.IsReminderEnabled, Is.False);
            Assert.That(view.Status, Is.EqualTo("Daily reminder disabled"));

            presenter.Dispose();
        }

        [Test]
        public async Task Enable_WhenUserToggles_RequestsAndSchedulesLocalizedDailyReminder()
        {
            RecordingNotificationSettingsView view =
                new RecordingNotificationSettingsView();
            RecordingLocalNotificationService notifications =
                new RecordingLocalNotificationService
                {
                    Authorization =
                        LocalNotificationAuthorizationStatus.NotDetermined,
                    RequestedAuthorization =
                        LocalNotificationAuthorizationStatus.Granted
                };
            NotificationSettingsPresenter presenter = CreatePresenter(
                view,
                notifications);
            presenter.Initialize();
            presenter.Activate();
            await WaitUntilAsync(() => view.IsInteractable);

            view.ChangeReminder(true);
            await WaitUntilAsync(() => notifications.ScheduleCount == 1);

            Assert.That(
                notifications.RequestAuthorizationCount,
                Is.EqualTo(1));
            Assert.That(notifications.LastRequest.Id, Is.EqualTo(ReminderId));
            Assert.That(
                notifications.LastRequest.Title,
                Is.EqualTo("Localized reminder title"));
            Assert.That(
                notifications.LastRequest.Body,
                Is.EqualTo("Localized reminder body"));
            Assert.That(
                notifications.LastRequest.Schedule.Kind,
                Is.EqualTo(
                    LocalNotificationScheduleKind.DailyLocalTime));
            Assert.That(notifications.LastRequest.Schedule.Hour, Is.EqualTo(19));
            Assert.That(notifications.LastRequest.Schedule.Minute, Is.Zero);
            Assert.That(view.IsReminderEnabled, Is.True);
            Assert.That(view.Status, Is.EqualTo("Daily reminder enabled"));

            presenter.Dispose();
        }

        [Test]
        public async Task Enable_WhenAlreadyOwned_DoesNotRequestOrReschedule()
        {
            RecordingNotificationSettingsView view =
                new RecordingNotificationSettingsView();
            RecordingLocalNotificationService notifications =
                new RecordingLocalNotificationService();
            notifications.OwnedIds.Add(ReminderId);
            NotificationSettingsPresenter presenter = CreatePresenter(
                view,
                notifications);
            presenter.Initialize();
            presenter.Activate();
            await WaitUntilAsync(() => view.IsInteractable);

            view.ChangeReminder(true);
            await WaitUntilAsync(() => view.IsInteractable);

            Assert.That(notifications.RefreshAuthorizationCount, Is.Zero);
            Assert.That(notifications.RequestAuthorizationCount, Is.Zero);
            Assert.That(notifications.ScheduleCount, Is.Zero);
            Assert.That(view.IsReminderEnabled, Is.True);

            presenter.Dispose();
        }

        [Test]
        public async Task Disable_WhenOwned_CancelsExactReminderId()
        {
            RecordingNotificationSettingsView view =
                new RecordingNotificationSettingsView();
            RecordingLocalNotificationService notifications =
                new RecordingLocalNotificationService();
            notifications.OwnedIds.Add(ReminderId);
            NotificationSettingsPresenter presenter = CreatePresenter(
                view,
                notifications);
            presenter.Initialize();
            presenter.Activate();
            await WaitUntilAsync(() => view.IsInteractable);

            view.ChangeReminder(false);
            await WaitUntilAsync(() => notifications.CancelCount == 1);

            Assert.That(notifications.LastCancelledId, Is.EqualTo(ReminderId));
            Assert.That(notifications.RequestAuthorizationCount, Is.Zero);
            Assert.That(view.IsReminderEnabled, Is.False);
            Assert.That(view.Status, Is.EqualTo("Daily reminder disabled"));

            presenter.Dispose();
        }

        [Test]
        public async Task Enable_WhenBlocked_OpensSettingsAndRestoresToggle()
        {
            RecordingNotificationSettingsView view =
                new RecordingNotificationSettingsView();
            RecordingLocalNotificationService notifications =
                new RecordingLocalNotificationService
                {
                    Authorization =
                        LocalNotificationAuthorizationStatus.Blocked
                };
            NotificationSettingsPresenter presenter = CreatePresenter(
                view,
                notifications);
            presenter.Initialize();
            presenter.Activate();
            await WaitUntilAsync(() => view.IsInteractable);

            view.ChangeReminder(true);
            await WaitUntilAsync(() => notifications.OpenSettingsCount == 1);

            Assert.That(notifications.RequestAuthorizationCount, Is.Zero);
            Assert.That(notifications.ScheduleCount, Is.Zero);
            Assert.That(view.IsReminderEnabled, Is.False);
            Assert.That(
                view.Status,
                Is.EqualTo("Allow notifications in system settings"));

            presenter.Dispose();
        }

        private NotificationSettingsPresenter CreatePresenter(
            INotificationSettingsView view,
            ILocalNotificationService notifications)
        {
            return new NotificationSettingsPresenter(
                view,
                notifications,
                new RecordingLocalization(),
                _config,
                new RecordingLogService());
        }

        private static async Task WaitUntilAsync(Func<bool> predicate)
        {
            for (int index = 0; index < 100 && !predicate(); index++)
            {
                await Task.Yield();
            }

            Assert.That(predicate(), Is.True, "Async operation did not finish.");
        }

        private sealed class RecordingNotificationSettingsView :
            INotificationSettingsView
        {
            public bool IsReminderEnabled { get; private set; }
            public bool IsInteractable { get; private set; }
            public string Status { get; private set; } = string.Empty;

            public event Action<bool> ReminderChanged;

            public void SetReminderEnabled(bool isEnabled)
            {
                IsReminderEnabled = isEnabled;
            }

            public void SetStatus(string value)
            {
                Status = value;
            }

            public void SetInteractable(bool isInteractable)
            {
                IsInteractable = isInteractable;
            }

            public void ChangeReminder(bool isEnabled)
            {
                ReminderChanged?.Invoke(isEnabled);
            }
        }

        private sealed class RecordingLocalNotificationService :
            ILocalNotificationService
        {
            public HashSet<string> OwnedIds { get; } =
                new HashSet<string>(StringComparer.Ordinal);

            public LocalNotificationAuthorizationStatus Authorization
            {
                get;
                set;
            } = LocalNotificationAuthorizationStatus.Granted;

            public LocalNotificationAuthorizationStatus RequestedAuthorization
            {
                get;
                set;
            } = LocalNotificationAuthorizationStatus.Granted;

            public int InitializeCount { get; private set; }
            public int RefreshAuthorizationCount { get; private set; }
            public int RequestAuthorizationCount { get; private set; }
            public int IsOwnedCount { get; private set; }
            public int ScheduleCount { get; private set; }
            public int CancelCount { get; private set; }
            public int OpenSettingsCount { get; private set; }
            public LocalNotificationRequest LastRequest { get; private set; }
            public string LastCancelledId { get; private set; } = string.Empty;

            public LocalNotificationServiceSnapshot Current =>
                new LocalNotificationServiceSnapshot(
                    LocalNotificationServiceState.Ready,
                    true,
                    Authorization,
                    OwnedIds.Count);

            public event Action<LocalNotificationServiceSnapshot> Changed
            {
                add { }
                remove { }
            }

            public event Action<LocalNotificationOpened> Opened
            {
                add { }
                remove { }
            }

            public Task InitializeAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                InitializeCount++;
                return Task.CompletedTask;
            }

            public Task<LocalNotificationAuthorizationStatus>
                RefreshAuthorizationAsync(
                    CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                RefreshAuthorizationCount++;
                return Task.FromResult(Authorization);
            }

            public Task<LocalNotificationAuthorizationStatus>
                RequestAuthorizationAsync(
                    CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                RequestAuthorizationCount++;
                Authorization = RequestedAuthorization;
                return Task.FromResult(Authorization);
            }

            public Task<LocalNotificationOperationResult> ScheduleAsync(
                LocalNotificationRequest request,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ScheduleCount++;
                LastRequest = request;
                OwnedIds.Add(request.Id);
                return SucceededAsync(request.Id);
            }

            public Task<bool> IsOwnedAsync(
                string id,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                IsOwnedCount++;
                return Task.FromResult(OwnedIds.Contains(id));
            }

            public Task<LocalNotificationOperationResult> CancelAsync(
                string id,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                CancelCount++;
                LastCancelledId = id;
                bool removed = OwnedIds.Remove(id);
                return Task.FromResult(
                    new LocalNotificationOperationResult(
                        removed
                            ? LocalNotificationOperationStatus.Succeeded
                            : LocalNotificationOperationStatus.NotFound,
                        id));
            }

            public Task<LocalNotificationOperationResult> CancelGroupAsync(
                string group,
                CancellationToken cancellationToken = default) =>
                SucceededAsync(group);

            public Task<LocalNotificationOperationResult> CancelAllOwnedAsync(
                CancellationToken cancellationToken = default)
            {
                OwnedIds.Clear();
                return SucceededAsync();
            }

            public Task<LocalNotificationOperationResult> ClearBadgeAsync(
                CancellationToken cancellationToken = default) =>
                SucceededAsync();

            public Task<LocalNotificationOperationResult> OpenSettingsAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                OpenSettingsCount++;
                return SucceededAsync();
            }

            private static Task<LocalNotificationOperationResult>
                SucceededAsync(string id = "") =>
                Task.FromResult(
                    new LocalNotificationOperationResult(
                        LocalNotificationOperationStatus.Succeeded,
                        id));
        }

        private sealed class RecordingLocalization : ILocalizationService
        {
            private readonly Dictionary<string, string> _values =
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["notification.engagement.title"] =
                        "Localized reminder title",
                    ["notification.engagement.body"] =
                        "Localized reminder body",
                    ["ui.settings.notifications.status.loading"] =
                        "Checking reminders...",
                    ["ui.settings.notifications.status.disabled"] =
                        "Daily reminder disabled",
                    ["ui.settings.notifications.status.enabled"] =
                        "Daily reminder enabled",
                    ["ui.settings.notifications.status.denied"] =
                        "Notification permission was denied",
                    ["ui.settings.notifications.status.blocked"] =
                        "Allow notifications in system settings",
                    ["ui.settings.notifications.status.unsupported"] =
                        "Notifications are unavailable",
                    ["ui.settings.notifications.status.failed"] =
                        "Could not update the reminder"
                };

            public string CurrentLocale => "en";
            public string FallbackLocale => "en";
            public IReadOnlyList<string> AvailableLocales =>
                new[] { "en" };

            public event Action<string> LocaleChanged
            {
                add { }
                remove { }
            }

            public void SetLocale(string locale)
            {
            }

            public bool TryGet(string key, out string value) =>
                _values.TryGetValue(key, out value);

            public string Get(string key, string fallback = null) =>
                TryGet(key, out string value)
                    ? value
                    : fallback ?? key;

            public string Format(string key, params object[] arguments) =>
                string.Format(Get(key), arguments);
        }

        private sealed class RecordingLogService : ILogService
        {
            public ILogService ForSource(string source) => this;

            public bool IsEnabled(LogLevel level) => true;

            public void Log(LogLevel level, string message)
            {
            }

            public void Log(
                LogLevel level,
                string message,
                Exception exception)
            {
            }
        }
    }
}
