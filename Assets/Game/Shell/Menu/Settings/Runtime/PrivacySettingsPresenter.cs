using System;
using System.Threading.Tasks;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;

namespace Game.Settings
{
    /// <summary>
    /// Shows the privacy row only where the ads consent provider says the player must be able to
    /// change consent (GDPR regions), and reopens that provider's form on request.
    /// </summary>
    public sealed class PrivacySettingsPresenter : Presenter<IPrivacySettingsView>
    {
        private readonly IAdvertisingConsentService _consent;
        private readonly ILogService _logging;
        private readonly AsyncInteractionGate _interactionGate = new AsyncInteractionGate();
        private bool _isListening;

        public PrivacySettingsPresenter(
            IPrivacySettingsView view,
            IAdvertisingConsentService consent,
            ILogService logging)
            : base(view)
        {
            _consent = consent;
            _logging = logging?.For<PrivacySettingsPresenter>()
                ?? throw new ArgumentNullException(nameof(logging));
        }

        protected override void OnInitialize()
        {
            View.SetVisible(false);
        }

        protected override void OnActivate()
        {
            if (_consent == null)
            {
                return;
            }

            View.ManageRequested += HandleManageRequested;
            _consent.Changed += HandleConsentChanged;
            _isListening = true;
            Publish(_consent.Current);
        }

        protected override void OnDeactivate()
        {
            StopListening();
        }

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
            View.ManageRequested -= HandleManageRequested;
            _consent.Changed -= HandleConsentChanged;
        }

        private void HandleConsentChanged(AdvertisingConsentSnapshot snapshot)
        {
            Publish(snapshot);
        }

        private void Publish(AdvertisingConsentSnapshot snapshot)
        {
            if (_isListening && !IsDisposed)
            {
                View.SetVisible(snapshot != null && snapshot.IsInitialized && snapshot.IsPrivacyOptionsRequired);
            }
        }

        private async void HandleManageRequested()
        {
            await ShowOptionsAsync();
        }

        private async Task ShowOptionsAsync()
        {
            if (!_interactionGate.TryEnter(out IDisposable lease))
            {
                return;
            }

            View.SetBusy(true);
            try
            {
                await _consent.ShowPrivacyOptionsAsync(LifetimeToken);
            }
            catch (OperationCanceledException) when (LifetimeToken.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _logging.Error("Showing the privacy options form failed.", exception);
            }
            finally
            {
                lease.Dispose();
                if (_isListening && !IsDisposed)
                {
                    View.SetBusy(false);
                    Publish(_consent.Current);
                }
            }
        }
    }
}
