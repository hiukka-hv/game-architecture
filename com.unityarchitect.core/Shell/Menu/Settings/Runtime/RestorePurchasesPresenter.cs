using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent.ApplicationUi.InAppNotifications;
using Game.Persistent.IAP;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;

namespace Game.Settings
{
    public sealed class RestorePurchasesPresenter : Presenter<IRestorePurchasesView>
    {
        internal static readonly InAppNotificationId NotificationId =
            new InAppNotificationId("settings.restore_purchases");

        private readonly IIAPService _iap;
        private readonly IAPPackClaims _claims;
        private readonly IInAppNotificationService _notifications;
        private readonly RestorePurchasesMessages _messages;
        private readonly TimeSpan _claimWait;
        private readonly bool _isOffered;
        private readonly ILogService _logging;
        private readonly AsyncInteractionGate _interactionGate = new AsyncInteractionGate();
        private bool _isListening;

        public RestorePurchasesPresenter(IRestorePurchasesView view, IIAPService iap, IAPPackClaims claims,
            IInAppNotificationService notifications, RestorePurchasesMessages messages, TimeSpan claimWait,
            bool isOffered, ILogService logging)
            : base(view)
        {
            _iap = iap;
            _claims = claims;
            _notifications = notifications ?? throw new ArgumentNullException(nameof(notifications));
            _messages = messages ?? throw new ArgumentNullException(nameof(messages));
            _claimWait = claimWait;
            _isOffered = isOffered;
            _logging = logging?.For<RestorePurchasesPresenter>() ?? throw new ArgumentNullException(nameof(logging));
        }

        protected override void OnInitialize() => View.SetVisible(_isOffered && _iap != null);

        protected override void OnActivate()
        {
            if (!_isOffered || _iap == null)
            {
                return;
            }

            View.RestoreRequested += HandleRestoreRequested;
            _isListening = true;
        }

        protected override void OnDeactivate() => StopListening();

        protected override void OnDispose()
        {
            StopListening();
            _interactionGate.Dispose();
        }

        private void StopListening()
        {
            if (!_isListening)
            {
                return;
            }

            _isListening = false;
            View.RestoreRequested -= HandleRestoreRequested;
        }

        private async void HandleRestoreRequested() => await RestoreAsync();

        private async Task RestoreAsync()
        {
            if (!_interactionGate.TryEnter(out IDisposable lease))
            {
                return;
            }

            View.SetBusy(true);
            try
            {
                (string messageKey, InAppNotificationSeverity severity) = await RunRestoreAsync(LifetimeToken);
                _notifications.Show(new InAppNotificationRequest(NotificationId, messageKey, severity,
                    InAppNotificationLifetime.Transient));
            }
            catch (OperationCanceledException) when (LifetimeToken.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _logging.Error("Showing the result of restoring purchases failed.", exception);
            }
            finally
            {
                lease.Dispose();
                if (_isListening && !IsDisposed)
                {
                    View.SetBusy(false);
                }
            }
        }

        private async Task<(string MessageKey, InAppNotificationSeverity Severity)> RunRestoreAsync(
            CancellationToken cancellationToken)
        {
            IAPRestoreResult result;
            try
            {
                result = await _iap.RestoreAsync(cancellationToken);
            }
            catch (TimeoutException)
            {
                // The store may still be asking the player to sign in; packs it reports later can be claimed too.
                return (_messages.PendingKey, InAppNotificationSeverity.Info);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                _logging.Error("Restoring purchases failed.", exception);
                return (_messages.FailedKey, InAppNotificationSeverity.Error);
            }

            if (!result.RequestSucceeded)
            {
                _logging.Warning($"The store did not restore purchases: {result.Message}");
                return (_messages.FailedKey, InAppNotificationSeverity.Error);
            }

            return await WaitForClaimAsync(cancellationToken)
                ? (_messages.ClaimReadyKey, InAppNotificationSeverity.Success)
                : (_messages.NothingKey, InAppNotificationSeverity.Info);
        }

        private async Task<bool> WaitForClaimAsync(CancellationToken cancellationToken)
        {
            // The store reports success before it hands over the restored orders.
            if (_claims == null || _claims.HasAny)
            {
                return _claims != null;
            }

            var arrived = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            void HandleClaimsChanged(string productId) => arrived.TrySetResult(true);

            _claims.Changed += HandleClaimsChanged;
            try
            {
                if (!_claims.HasAny)
                {
                    await Task.WhenAny(arrived.Task, Task.Delay(_claimWait, cancellationToken));
                    cancellationToken.ThrowIfCancellationRequested();
                }

                return _claims.HasAny;
            }
            finally
            {
                _claims.Changed -= HandleClaimsChanged;
            }
        }
    }
}
