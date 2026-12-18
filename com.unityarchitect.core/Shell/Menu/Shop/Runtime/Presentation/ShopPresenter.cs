using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent.IAP;
using Game.Rewards;
using Game.Tracking;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;
using UnityArchitect.Systems.UINavigation;

namespace Game.Shop
{
    /// <summary>
    /// Lists the packs the player can buy, with store prices and running sales, and starts one purchase at a time.
    /// Rewards are granted by the pack purchase processor, not here: the Shop only shows the outcome. Lives while
    /// the Shop popup does; runs on the main thread.
    /// </summary>
    public sealed class ShopPresenter : Presenter<IShopView>
    {
        /// <summary>The price text of a pack the player owns and can claim again.</summary>
        public const string ClaimKey = "ui.shop.claim";

        private readonly IIAPService _iap;
        private readonly IAPPackService _packs;
        private readonly ILocalizationService _localization;
        private readonly IUIPopupService _popups;
        private readonly ILogService _logging;
        private readonly RewardsConfig _rewards;
        private readonly IapPromotionTracking _tracking;
        private readonly Func<string> _trackingPlacement;
        private readonly string _earnPlacement;
        private readonly RewardIcons _icons;
        private readonly IAPPackPurchases _purchases;
        private readonly AsyncInteractionGate _interactionGate = new AsyncInteractionGate();

        private bool _initializationActive;
        private bool _interactionActive;
        private bool _viewActive;
        private string _busyPackId;
        private string _operationStatusKey;

        public ShopPresenter(IShopView view, IIAPService iap, IAPPackService packs, ILocalizationService localization,
            IUIPopupService popups, ILogService logging, RewardsConfig rewards = null,
            IapPromotionTracking tracking = null, string trackingPlacement = "shop", RewardIcons icons = null)
            : this(view, iap, packs, localization, popups, logging, rewards, tracking,
                () => trackingPlacement, icons)
        {
        }

        /// <param name="trackingPlacement">Read each time the Shop is shown, so the button that opened it is
        /// reported.</param>
        /// <param name="earnPlacement">Where a pack bought here is earned (<c>resource_earn</c>); empty reports the
        /// tracking placement.</param>
        public ShopPresenter(IShopView view, IIAPService iap, IAPPackService packs, ILocalizationService localization,
            IUIPopupService popups, ILogService logging, RewardsConfig rewards, IapPromotionTracking tracking,
            Func<string> trackingPlacement, RewardIcons icons, string earnPlacement = null,
            IAPPackPurchases purchases = null)
            : base(view)
        {
            _iap = iap ?? throw new ArgumentNullException(nameof(iap));
            _packs = packs ?? throw new ArgumentNullException(nameof(packs));
            _localization = localization ?? throw new ArgumentNullException(nameof(localization));
            _popups = popups ?? throw new ArgumentNullException(nameof(popups));
            _logging = logging?.For<ShopPresenter>() ?? throw new ArgumentNullException(nameof(logging));
            _rewards = rewards;
            _tracking = tracking;
            _trackingPlacement = trackingPlacement ?? (() => string.Empty);
            _icons = icons;
            _earnPlacement = earnPlacement;
            _purchases = purchases;
        }

        protected override void OnInitialize()
        {
            ResetBusyState();
            Render();
        }

        protected override void OnActivate()
        {
            _viewActive = true;
            View.PurchaseRequested += OnPurchaseRequested;
            View.RestoreRequested += OnRestoreRequested;
            View.CloseRequested += OnCloseRequested;
            _iap.Changed += OnIAPChanged;
            _iap.PurchaseCompleted += OnPurchaseCompleted;
            _packs.Changed += OnPackChanged;
            _localization.LocaleChanged += OnLocaleChanged;

            ResetBusyState();
            Render();
            _tracking?.TrackShow(Placement(), IapPromotionTracking.ShopShowType);
            EnsureInitialized();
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
            if (_initializationActive || state == IAPServiceState.Ready || state == IAPServiceState.Initializing ||
                (state == IAPServiceState.Degraded && current.CanPurchase))
            {
                return;
            }

            _initializationActive = true;
            Render();
            try
            {
                await _iap.InitializeAsync(LifetimeToken);
                await _iap.RetryPendingAsync(LifetimeToken);
            }
            catch (OperationCanceledException) when (LifetimeToken.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _logging.Error("Initializing the Shop failed.", exception);
            }
            finally
            {
                _initializationActive = false;
                RenderIfShown();
            }
        }

        // Packs sold only elsewhere, such as an offer popup, stay out of the Shop.
        private IEnumerable<IAPPackOffer> ShopOffers() => _packs.GetOffers().Where(offer => offer.Pack.SoldInShop);

        private async void OnPurchaseRequested(string packId)
        {
            IAPPackOffer offer = ShopOffers().FirstOrDefault(item => item.Pack.Id == packId);
            if (offer == null)
            {
                return;
            }

            _tracking?.TrackClick(Placement(), IapPromotionTracking.ShopShowType, packId, offer.ProductId,
                _earnPlacement);
            await RunInteractionAsync(ShopInteraction.Purchase, packId, async token =>
            {
                IAPPurchaseResult result = _purchases != null
                    ? await _purchases.PurchaseAsync(offer.ProductId, View.PackAnchor(packId), token)
                    : await _iap.PurchaseAsync(offer.ProductId, token);
                _operationStatusKey = GetPurchaseStatusKey(result.Status);
            }, "Purchasing a Shop pack failed.");
        }

        private async void OnRestoreRequested()
        {
            await RunInteractionAsync(ShopInteraction.Restore, null, async token =>
            {
                IAPRestoreResult result = await _iap.RestoreAsync(token);
                _operationStatusKey = result.RequestSucceeded
                    ? "ui.shop.status.restore_requested"
                    : "ui.shop.status.restore_failed";
            }, "Restoring purchases failed.");
        }

        private async void OnCloseRequested()
        {
            await RunInteractionAsync(ShopInteraction.Close, null, async token =>
            {
                if (!await _popups.DismissAsync(token))
                {
                    throw new InvalidOperationException("The Shop popup is not active.");
                }
            }, "Closing the Shop failed.");
        }

        private async Task RunInteractionAsync(ShopInteraction interaction, string packId,
            Func<CancellationToken, Task> operation, string failureMessage)
        {
            if (!_interactionGate.TryEnter(out IDisposable lease))
            {
                return;
            }

            using (lease)
            {
                _interactionActive = true;
                _busyPackId = packId;
                if (interaction == ShopInteraction.Purchase)
                {
                    _operationStatusKey = "ui.shop.status.purchasing";
                }

                SetBusy(interaction, true);
                Render();
                try
                {
                    await operation(LifetimeToken);
                }
                catch (OperationCanceledException) when (LifetimeToken.IsCancellationRequested)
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
                    _busyPackId = null;
                    if (!IsDisposed)
                    {
                        SetBusy(interaction, false);
                        RenderIfShown();
                    }
                }
            }
        }

        private void OnIAPChanged(IAPServiceSnapshot snapshot) => RenderIfShown();

        private void OnPackChanged(IAPPack pack) => RenderIfShown();

        private void OnLocaleChanged(string locale) => RenderIfShown();

        // A purchase finished outside this Shop's request (a pending order, another screen) still updates the status.
        private void OnPurchaseCompleted(IAPPurchaseResult result)
        {
            if (_packs.Catalog.FindByProduct(result.ProductId) == null)
            {
                return;
            }

            _operationStatusKey = GetPurchaseStatusKey(result.Status);
            RenderIfShown();
        }

        private void RenderIfShown()
        {
            if (!IsDisposed && _viewActive)
            {
                Render();
            }
        }

        private void Render()
        {
            IAPServiceSnapshot snapshot = _iap.Current;
            View.SetPacks(ShopOffers().Select(offer => ItemOf(offer, snapshot)).ToList());

            string statusKey = _operationStatusKey ?? GetServiceStatusKey(snapshot.State);
            View.SetStatus(Text(statusKey, statusKey));
            bool ready = snapshot.State == IAPServiceState.Ready || snapshot.State == IAPServiceState.Degraded;
            View.SetRestoreInteractable(!_interactionActive && !_initializationActive && ready);
            View.SetCloseInteractable(!_interactionActive);
        }

        private ShopPackItem ItemOf(IAPPackOffer offer, IAPServiceSnapshot snapshot)
        {
            bool hasProduct = snapshot.TryGetProduct(offer.ProductId, out IAPProductSnapshot product);
            bool available = hasProduct && product.Availability == IAPProductAvailability.Available;
            IAPProductSnapshot original = null;
            bool hasOriginal = offer.OriginalProductId != null &&
                snapshot.TryGetProduct(offer.OriginalProductId, out original);
            bool claim = offer.IsClaimable;
            return new ShopPackItem
            {
                PackId = offer.Pack.Id,
                Style = offer.Pack.ShopStyle,
                Icon = offer.Pack.Icon,
                RewardItems = offer.Pack.Rewards.Select(RewardItemOf).ToList(),
                Title = hasProduct && !string.IsNullOrWhiteSpace(product.Title)
                    ? product.Title
                    : Text("ui.shop.product.unavailable", "Product unavailable"),
                Rewards = string.Join(" + ", offer.Pack.Rewards.Select(RewardText)),
                Price = claim ? Text(ClaimKey, "Claim")
                    : available ? product.LocalizedPrice : Text("ui.shop.price.unavailable", "Price unavailable"),
                OriginalPrice = hasOriginal && !claim ? original.LocalizedPrice : null,
                SaleEnds = offer.SaleEnds.HasValue && !claim
                    ? SaleEndsText(offer.SaleEnds.Value - _packs.UtcNow)
                    : null,
                IsInteractable = !_interactionActive && !_initializationActive && (claim || (snapshot.CanPurchase &&
                    available && !snapshot.HasActivePurchase(offer.ProductId))),
                IsBusy = _busyPackId == offer.Pack.Id,
                IsClaim = claim,
            };
        }

        private ShopRewardItem RewardItemOf(RewardEntry reward) => new ShopRewardItem
        {
            Kind = reward.Kind,
            Amount = reward.Amount,
            Icon = _icons != null ? _icons.IconOf(reward) : reward.Icon,
            IsCurrency = _rewards != null && _rewards.CurrencyIds.Contains(reward.Kind),
        };

        private string Placement() => _trackingPlacement() ?? string.Empty;

        // A currency shows its localized name; another kind (a booster) shows its id until the game names it.
        private string RewardText(RewardEntry reward)
        {
            string nameKey = _rewards?.NameKeyOf(reward.Kind);
            return $"{reward.Amount} {(nameKey == null ? reward.Kind : Text(nameKey, reward.Kind))}";
        }

        private string SaleEndsText(TimeSpan left)
        {
            string time = left.TotalHours >= 1d
                ? $"{(int)left.TotalHours}h {left.Minutes:00}m"
                : $"{Math.Max(0, left.Minutes)}m";
            return string.Format(Text("ui.shop.sale_ends", "Ends in {0}"), time);
        }

        private string Text(string key, string fallback) => _localization.Get(key, fallback);

        private void SetBusy(ShopInteraction interaction, bool isBusy)
        {
            if (interaction == ShopInteraction.Restore)
            {
                View.SetRestoreBusy(isBusy);
            }
            else if (interaction == ShopInteraction.Close)
            {
                View.SetCloseBusy(isBusy);
            }
        }

        private void ResetBusyState()
        {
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
            _packs.Changed -= OnPackChanged;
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
