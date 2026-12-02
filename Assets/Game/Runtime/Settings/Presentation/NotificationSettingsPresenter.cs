using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.LocalNotifications;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;

namespace Game.Settings
{
    public sealed class NotificationSettingsPresenter :
        Presenter<INotificationSettingsView>
    {
        private const string LoadingKey =
            "ui.settings.notifications.status.loading";
        private const string DisabledKey =
            "ui.settings.notifications.status.disabled";
        private const string EnabledKey =
            "ui.settings.notifications.status.enabled";
        private const string DeniedKey =
            "ui.settings.notifications.status.denied";
        private const string BlockedKey =
            "ui.settings.notifications.status.blocked";
        private const string UnsupportedKey =
            "ui.settings.notifications.status.unsupported";
        private const string FailedKey =
            "ui.settings.notifications.status.failed";

        private readonly ILocalNotificationService _notifications;
        private readonly ILocalizationService _localization;
        private readonly SettingsNotificationConfig _config;
        private readonly ILogService _logging;
        private readonly AsyncInteractionGate _interactionGate =
            new AsyncInteractionGate();
        private readonly CancellationTokenSource _lifetimeSource =
            new CancellationTokenSource();

        private NotificationSettingsStatus _status =
            NotificationSettingsStatus.Loading;
        private bool _isReminderEnabled;
        private bool _isListening;

        public NotificationSettingsPresenter(
            INotificationSettingsView view,
            ILocalNotificationService notifications,
            ILocalizationService localization,
            SettingsNotificationConfig config,
            ILogService logging)
            : base(view)
        {
            _notifications = notifications
                ?? throw new ArgumentNullException(nameof(notifications));
            _localization = localization
                ?? throw new ArgumentNullException(nameof(localization));
            _config = config
                ?? throw new ArgumentNullException(nameof(config));
            _logging = logging
                ?.For<NotificationSettingsPresenter>()
                ?? throw new ArgumentNullException(nameof(logging));
            _config.Validate();
        }

        protected override void OnInitialize()
        {
            View.SetReminderEnabled(false);
            View.SetStatus(Localize(LoadingKey, "Checking reminders..."));
            View.SetInteractable(false);
        }

        protected override void OnActivate()
        {
            View.ReminderChanged += HandleReminderChanged;
            _localization.LocaleChanged += HandleLocaleChanged;
            _isListening = true;
            ObserveRefreshAsync();
        }

        protected override void OnDeactivate()
        {
            _isListening = false;
            View.ReminderChanged -= HandleReminderChanged;
            _localization.LocaleChanged -= HandleLocaleChanged;
        }

        protected override void OnDispose()
        {
            _isListening = false;
            View.ReminderChanged -= HandleReminderChanged;
            _localization.LocaleChanged -= HandleLocaleChanged;
            _lifetimeSource.Cancel();
            _lifetimeSource.Dispose();
            _interactionGate.Dispose();
            View.SetInteractable(false);
        }

        private async void ObserveRefreshAsync()
        {
            await RefreshAsync();
        }

        private async Task RefreshAsync()
        {
            if (!_interactionGate.TryEnter(out IDisposable lease))
            {
                return;
            }

            SetInteractable(false);

            try
            {
                await _notifications.InitializeAsync(_lifetimeSource.Token);
                _isReminderEnabled = await _notifications.IsOwnedAsync(
                    _config.NotificationId,
                    _lifetimeSource.Token);
                _status = ResolveStatus(
                    _notifications.Current,
                    _isReminderEnabled);
            }
            catch (OperationCanceledException)
                when (_lifetimeSource.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _status = NotificationSettingsStatus.Failed;
                _logging.Error(
                    "Loading notification reminder state failed.",
                    exception);
            }
            finally
            {
                lease.Dispose();
                PublishView();
            }
        }

        private async void HandleReminderChanged(bool isEnabled)
        {
            await ChangeReminderAsync(isEnabled);
        }

        private async Task ChangeReminderAsync(bool isEnabled)
        {
            bool previousEnabled = _isReminderEnabled;

            if (!_interactionGate.TryEnter(out IDisposable lease))
            {
                PublishView();
                return;
            }

            SetInteractable(false);
            _status = NotificationSettingsStatus.Loading;
            PublishStatus();

            try
            {
                await _notifications.InitializeAsync(_lifetimeSource.Token);

                if (isEnabled)
                {
                    await EnableReminderAsync();
                }
                else
                {
                    await DisableReminderAsync();
                }
            }
            catch (OperationCanceledException)
                when (_lifetimeSource.IsCancellationRequested)
            {
                _isReminderEnabled = previousEnabled;
            }
            catch (Exception exception)
            {
                _isReminderEnabled = previousEnabled;
                _status = NotificationSettingsStatus.Failed;
                _logging.Error(
                    "Changing notification reminder state failed.",
                    exception);
            }
            finally
            {
                lease.Dispose();
                PublishView();
            }
        }

        private async Task EnableReminderAsync()
        {
            bool isAlreadyOwned = await _notifications.IsOwnedAsync(_config.NotificationId, _lifetimeSource.Token);

            if (isAlreadyOwned)
            {
                SetReminder(true, NotificationSettingsStatus.Enabled);
                return;
            }

            LocalNotificationAuthorizationStatus authorization = await ResolveAuthorizationAsync();

            if (authorization == LocalNotificationAuthorizationStatus.Blocked)
            {
                await OpenSettingsAsync();
            }

            if (authorization != LocalNotificationAuthorizationStatus.Granted)
            {
                SetReminder(false, GetStatusFor(authorization));
                return;
            }

            LocalNotificationOperationResult result = await _notifications.ScheduleAsync(
                _config.CreateRequest(_localization),
                _lifetimeSource.Token);

            if (!result.Success)
            {
                SetReminder(false, NotificationSettingsStatus.Failed);
                LogOperationFailure("Scheduling", result);
                return;
            }

            SetReminder(true, NotificationSettingsStatus.Enabled);
        }

        /// <summary>Reads the current permission and asks the user only when it is still undecided.</summary>
        private async Task<LocalNotificationAuthorizationStatus> ResolveAuthorizationAsync()
        {
            LocalNotificationAuthorizationStatus authorization =
                await _notifications.RefreshAuthorizationAsync(_lifetimeSource.Token);

            if (authorization == LocalNotificationAuthorizationStatus.NotDetermined ||
                authorization == LocalNotificationAuthorizationStatus.Unknown)
            {
                authorization = await _notifications.RequestAuthorizationAsync(_lifetimeSource.Token);
            }

            return authorization;
        }

        private static NotificationSettingsStatus GetStatusFor(LocalNotificationAuthorizationStatus authorization)
        {
            switch (authorization)
            {
                case LocalNotificationAuthorizationStatus.Blocked:
                    return NotificationSettingsStatus.Blocked;
                case LocalNotificationAuthorizationStatus.Denied:
                    return NotificationSettingsStatus.Denied;
                case LocalNotificationAuthorizationStatus.Unsupported:
                    return NotificationSettingsStatus.Unsupported;
                default:
                    return NotificationSettingsStatus.Failed;
            }
        }

        private void SetReminder(bool isEnabled, NotificationSettingsStatus status)
        {
            _isReminderEnabled = isEnabled;
            _status = status;
        }

        private async Task DisableReminderAsync()
        {
            LocalNotificationOperationResult result =
                await _notifications.CancelAsync(
                    _config.NotificationId,
                    _lifetimeSource.Token);

            if (result.Success ||
                result.Status == LocalNotificationOperationStatus.NotFound)
            {
                _isReminderEnabled = false;
                _status = NotificationSettingsStatus.Disabled;
                return;
            }

            _isReminderEnabled = await _notifications.IsOwnedAsync(
                _config.NotificationId,
                _lifetimeSource.Token);
            _status = result.Status ==
                LocalNotificationOperationStatus.Unsupported
                ? NotificationSettingsStatus.Unsupported
                : NotificationSettingsStatus.Failed;
            LogOperationFailure("Cancelling", result);
        }

        private async Task OpenSettingsAsync()
        {
            LocalNotificationOperationResult result =
                await _notifications.OpenSettingsAsync(
                    _lifetimeSource.Token);
            if (!result.Success)
            {
                LogOperationFailure("Opening notification settings", result);
            }
        }

        private void HandleLocaleChanged(string locale)
        {
            PublishStatus();
        }

        private void PublishView()
        {
            if (!_isListening || IsDisposed)
            {
                return;
            }

            View.SetReminderEnabled(_isReminderEnabled);
            PublishStatus();
            View.SetInteractable(
                _status != NotificationSettingsStatus.Loading &&
                _status != NotificationSettingsStatus.Unsupported);
        }

        private void PublishStatus()
        {
            if (!_isListening || IsDisposed)
            {
                return;
            }

            string key;
            string fallback;

            switch (_status)
            {
                case NotificationSettingsStatus.Loading:
                    key = LoadingKey;
                    fallback = "Checking reminders...";
                    break;
                case NotificationSettingsStatus.Enabled:
                    key = EnabledKey;
                    fallback = "Daily reminder enabled";
                    break;
                case NotificationSettingsStatus.Denied:
                    key = DeniedKey;
                    fallback = "Notification permission was denied";
                    break;
                case NotificationSettingsStatus.Blocked:
                    key = BlockedKey;
                    fallback = "Allow notifications in system settings";
                    break;
                case NotificationSettingsStatus.Unsupported:
                    key = UnsupportedKey;
                    fallback = "Notifications are unavailable";
                    break;
                case NotificationSettingsStatus.Failed:
                    key = FailedKey;
                    fallback = "Could not update the reminder";
                    break;
                default:
                    key = DisabledKey;
                    fallback = "Daily reminder disabled";
                    break;
            }

            View.SetStatus(Localize(key, fallback));
        }

        private void SetInteractable(bool isInteractable)
        {
            if (_isListening && !IsDisposed)
            {
                View.SetInteractable(isInteractable);
            }
        }

        private string Localize(string key, string fallback)
        {
            return _localization.Get(key, fallback);
        }

        private void LogOperationFailure(
            string operation,
            LocalNotificationOperationResult result)
        {
            _logging.Warning(
                $"{operation} the settings reminder returned " +
                $"'{result.Status}'. {result.Error}".Trim());
        }

        private static NotificationSettingsStatus ResolveStatus(
            LocalNotificationServiceSnapshot snapshot,
            bool isOwned)
        {
            if (!snapshot.IsSupported ||
                snapshot.Authorization ==
                LocalNotificationAuthorizationStatus.Unsupported)
            {
                return NotificationSettingsStatus.Unsupported;
            }

            if (isOwned)
            {
                return NotificationSettingsStatus.Enabled;
            }

            switch (snapshot.Authorization)
            {
                case LocalNotificationAuthorizationStatus.Denied:
                    return NotificationSettingsStatus.Denied;
                case LocalNotificationAuthorizationStatus.Blocked:
                    return NotificationSettingsStatus.Blocked;
                default:
                    return NotificationSettingsStatus.Disabled;
            }
        }

        private enum NotificationSettingsStatus
        {
            Loading,
            Disabled,
            Enabled,
            Denied,
            Blocked,
            Unsupported,
            Failed
        }
    }
}
