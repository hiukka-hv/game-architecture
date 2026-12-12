using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent.IAP;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;
using UnityArchitect.Systems.UINavigation;

namespace Game.Shop
{
    public sealed class ShopPresenter : Presenter<IShopView>
    {
        private readonly IIAPService _iap;
        private readonly ILocalizationService _localization;
        private readonly IUIPopupService _popups;
        private readonly ILogService _logging;
        private readonly string _productId;
        private readonly IGameEntitlement _entitlement;
        private readonly AsyncInteractionGate _interactionGate =
            new AsyncInteractionGate();

        private bool _initializationActive;
        private bool _interactionActive;
        private bool _viewActive;
        private bool _isOwned;
        private string _operationStatusKey;

        public ShopPresenter(
            IShopView view,
            IIAPService iap,
            ILocalizationService localization,
            IUIPopupService popups,
            ILogService logging,
            string productId,
            IGameEntitlement entitlement = null)
            : base(view)
        {
            _iap = iap ?? throw new ArgumentNullException(nameof(iap));
            _localization = localization
                ?? throw new ArgumentNullException(nameof(localization));
            _popups = popups
                ?? throw new ArgumentNullException(nameof(popups));
            _logging = logging
                ?.For<ShopPresenter>()
                ?? throw new ArgumentNullException(nameof(logging));
            _productId = IAPProductId.Require(
                productId,
                nameof(productId));
            _entitlement = entitlement != null &&
                string.Equals(entitlement.ProductId, _productId, StringComparison.Ordinal)
                    ? entitlement
                    : null;
        }

        protected override void OnInitialize()
        {
            ResetBusyState();
            Render(_iap.Current);
        }

        protected override void OnActivate()
        {
            _viewActive = true;
            View.PurchaseRequested += OnPurchaseRequested;
            View.RestoreRequested += OnRestoreRequested;
            View.CloseRequested += OnCloseRequested;
            _iap.Changed += OnIAPChanged;
            _iap.PurchaseCompleted += OnPurchaseCompleted;
            _localization.LocaleChanged += OnLocaleChanged;

            ResetBusyState();
            Render(_iap.Current);
            EnsureInitialized();
            RefreshOwnership();
        }

        protected override void OnDeactivate()
        {
            _viewActive = false;
            Unsubscribe();
            ResetBusyState();
        }

        protected override void OnDispose()
        {
            _viewActive = false;
            Unsubscribe();
            _interactionGate.Dispose();
            ResetBusyState();
        }

        private async void EnsureInitialized()
        {
            IAPServiceSnapshot current = _iap.Current;
            IAPServiceState state = current.State;
            if (_initializationActive ||
                state == IAPServiceState.Ready ||
                (state == IAPServiceState.Degraded && current.CanPurchase) ||
                state == IAPServiceState.Initializing)
            {
                return;
            }

            _initializationActive = true;
            Render(_iap.Current);
            try
            {
                await _iap.InitializeAsync(LifetimeToken);
                await _iap.RetryPendingAsync(LifetimeToken);
            }
            catch (OperationCanceledException)
                when (LifetimeToken.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _logging.Error("Initializing the Shop failed.", exception);
            }
            finally
            {
                _initializationActive = false;
                if (!IsDisposed && _viewActive)
                {
                    Render(_iap.Current);
                }
            }
        }

        // A failed read leaves the store usable: the provider still refuses to sell an owned product twice.
        private async void RefreshOwnership()
        {
            if (_entitlement == null)
            {
                return;
            }

            try
            {
                bool isOwned = await _entitlement.IsGrantedAsync(LifetimeToken);
                if (IsDisposed)
                {
                    return;
                }

                _isOwned = isOwned;
                if (_viewActive)
                {
                    Render(_iap.Current);
                }
            }
            catch (OperationCanceledException)
                when (LifetimeToken.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _logging.Error("Reading the Shop entitlement failed.", exception);
            }
        }

        private async void OnPurchaseRequested()
        {
            await RunInteractionAsync(
                ShopInteraction.Purchase,
                async token =>
                {
                    IAPPurchaseResult result = await _iap.PurchaseAsync(
                        _productId,
                        token);
                    _operationStatusKey = GetPurchaseStatusKey(result.Status);
                },
                "Purchasing the Shop product failed.");
        }

        private async void OnRestoreRequested()
        {
            await RunInteractionAsync(
                ShopInteraction.Restore,
                async token =>
                {
                    IAPRestoreResult result =
                        await _iap.RestoreAsync(token);
                    _operationStatusKey = result.RequestSucceeded
                        ? "ui.shop.status.restore_requested"
                        : "ui.shop.status.restore_failed";
                },
                "Restoring purchases failed.");
        }

        private async void OnCloseRequested()
        {
            await RunInteractionAsync(
                ShopInteraction.Close,
                async token =>
                {
                    bool dismissed = await _popups.DismissAsync(token);
                    if (!dismissed)
                    {
                        throw new InvalidOperationException(
                            "The Shop popup is not active.");
                    }
                },
                "Closing the Shop failed.");
        }

        private async Task RunInteractionAsync(
            ShopInteraction interaction,
            Func<CancellationToken, Task> operation,
            string failureMessage)
        {
            if (!_interactionGate.TryEnter(out IDisposable lease))
            {
                return;
            }

            using (lease)
            {
                _interactionActive = true;
                if (interaction == ShopInteraction.Purchase)
                {
                    _operationStatusKey = "ui.shop.status.purchasing";
                }

                SetBusy(interaction, true);
                Render(_iap.Current);
                try
                {
                    await operation(LifetimeToken);
                }
                catch (OperationCanceledException)
                    when (LifetimeToken.IsCancellationRequested)
                {
                }
                catch (Exception exception)
                {
                    _operationStatusKey = "ui.shop.status.operation_failed";
                    _logging.Error(failureMessage, exception);
                }
                finally
                {
                    _interactionActive = false;
                    if (!IsDisposed)
                    {
                        SetBusy(interaction, false);
                        if (_viewActive)
                        {
                            Render(_iap.Current);
                        }
                    }
                }
            }
        }

        private void OnIAPChanged(IAPServiceSnapshot snapshot)
        {
            if (!IsDisposed && _viewActive)
            {
                Render(snapshot);
            }
        }

        private void OnPurchaseCompleted(IAPPurchaseResult result)
        {
            if (!string.Equals(
                    result.ProductId,
                    _productId,
                    StringComparison.Ordinal))
            {
                return;
            }

            _operationStatusKey = GetPurchaseStatusKey(result.Status);
            if (!IsDisposed && _viewActive)
            {
                Render(_iap.Current);
                RefreshOwnership();
            }
        }

        private void OnLocaleChanged(string locale)
        {
            Render(_iap.Current);
        }

        private void Render(IAPServiceSnapshot snapshot)
        {
            bool hasProduct = snapshot.TryGetProduct(
                _productId,
                out IAPProductSnapshot product);

            View.SetProductTitle(
                hasProduct && !string.IsNullOrWhiteSpace(product.Title)
                    ? product.Title
                    : Text("ui.shop.product.unavailable", "Product unavailable"));
            View.SetProductDescription(
                hasProduct ? product.Description : string.Empty);
            View.SetPrice(
                hasProduct &&
                product.Availability == IAPProductAvailability.Available
                    ? product.LocalizedPrice
                    : Text("ui.shop.price.unavailable", "Price unavailable"));

            string statusKey = _operationStatusKey ??
                               (_isOwned ? "ui.shop.status.purchased" : GetServiceStatusKey(snapshot.State));
            View.SetStatus(Text(statusKey, statusKey));

            bool ready = snapshot.State == IAPServiceState.Ready ||
                         snapshot.State == IAPServiceState.Degraded;
            bool productAvailable = hasProduct &&
                product.Availability == IAPProductAvailability.Available;
            View.SetPurchaseInteractable(
                !_interactionActive &&
                !_initializationActive &&
                !_isOwned &&
                snapshot.CanPurchase &&
                productAvailable);
            View.SetRestoreInteractable(
                !_interactionActive &&
                !_initializationActive &&
                ready);
            View.SetCloseInteractable(!_interactionActive);
        }

        private string Text(string key, string fallback) =>
            _localization.Get(key, fallback);

        private void SetBusy(
            ShopInteraction interaction,
            bool isBusy)
        {
            switch (interaction)
            {
                case ShopInteraction.Purchase:
                    View.SetPurchaseBusy(isBusy);
                    break;
                case ShopInteraction.Restore:
                    View.SetRestoreBusy(isBusy);
                    break;
                case ShopInteraction.Close:
                    View.SetCloseBusy(isBusy);
                    break;
            }
        }

        private void ResetBusyState()
        {
            View.SetPurchaseBusy(false);
            View.SetRestoreBusy(false);
            View.SetCloseBusy(false);
        }

        private void Unsubscribe()
        {
            View.PurchaseRequested -= OnPurchaseRequested;
            View.RestoreRequested -= OnRestoreRequested;
            View.CloseRequested -= OnCloseRequested;
            _iap.Changed -= OnIAPChanged;
            _iap.PurchaseCompleted -= OnPurchaseCompleted;
            _localization.LocaleChanged -= OnLocaleChanged;
        }

        private static string GetServiceStatusKey(IAPServiceState state)
        {
            switch (state)
            {
                case IAPServiceState.Initializing:
                    return "ui.shop.status.initializing";
                case IAPServiceState.Ready:
                    return "ui.shop.status.ready";
                case IAPServiceState.Degraded:
                    return "ui.shop.status.degraded";
                case IAPServiceState.Failed:
                    return "ui.shop.status.failed";
                default:
                    return "ui.shop.status.unavailable";
            }
        }

        private static string GetPurchaseStatusKey(IAPPurchaseStatus status)
        {
            switch (status)
            {
                case IAPPurchaseStatus.Succeeded:
                    return "ui.shop.status.purchased";
                case IAPPurchaseStatus.Deferred:
                    return "ui.shop.status.pending";
                case IAPPurchaseStatus.Cancelled:
                    return "ui.shop.status.cancelled";
                case IAPPurchaseStatus.Unavailable:
                    return "ui.shop.status.unavailable";
                default:
                    return "ui.shop.status.purchase_failed";
            }
        }

        private enum ShopInteraction
        {
            Purchase,
            Restore,
            Close
        }
    }
}
