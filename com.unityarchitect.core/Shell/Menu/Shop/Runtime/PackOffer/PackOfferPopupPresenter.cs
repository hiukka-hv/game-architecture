using System;
using Game.Persistent.IAP;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.UINavigation;

namespace Game.Shop
{
    /// <summary>
    /// Sells one pack in its own popup through a <see cref="PackOfferRow"/>, under the placement that opened it,
    /// and closes the popup once the pack is sold out. Main thread only, for the lifetime of its popup.
    /// </summary>
    public sealed class PackOfferPopupPresenter : Presenter<PackOfferPopupView>
    {
        private readonly PackOfferPopupNavigationTarget _target;
        private readonly IUIPopupService _popups;
        private readonly ILogService _log;
        private readonly PackOfferRow _row;
        private bool _active;
        private bool _closing;

        internal PackOfferPopupPresenter(PackOfferPopupView view,
            PackOfferPopupNavigationTarget target, IAPPack pack, PackOfferRow.Services services,
            IUIPopupService popups, string fallbackPlacement, string earnPlacement = null)
            : base(view)
        {
            _target = target ?? throw new ArgumentNullException(nameof(target));
            _popups = popups ?? throw new ArgumentNullException(nameof(popups));
            _log = services?.Log.For<PackOfferPopupPresenter>() ??
                throw new ArgumentNullException(nameof(services));
            string fallback = fallbackPlacement ?? string.Empty;
            _row = new PackOfferRow(view.Pack, pack, services, () => _target.Current?.Placement ?? fallback,
                earnPlacement);
        }

        protected override void OnActivate()
        {
            _active = true;
            View.CloseRequested += Close;
            _row.SoldOut += Close;
            _row.Start(LifetimeToken);
            View.SetCloseInteractable(true);
        }

        protected override void OnDeactivate() => Stop();

        protected override void OnDispose() => Stop();

        private void Stop()
        {
            if (!_active)
            {
                return;
            }

            _active = false;
            View.CloseRequested -= Close;
            _row.SoldOut -= Close;
            _row.Stop();
        }

        // A pack bought here, on another screen or restored has nothing left to sell, so the popup closes.
        private async void Close()
        {
            if (_closing)
            {
                return;
            }

            _closing = true;
            View.SetCloseInteractable(false);
            try
            {
                await _popups.DismissAsync(_target.Route, LifetimeToken);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                _log.Error("Closing the pack offer popup failed.", exception);
            }
            finally
            {
                _closing = false;
                if (_active)
                {
                    View.SetCloseInteractable(true);
                }
            }
        }
    }
}
