using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Game.Persistent;
using Game.Persistent.IAP;
using Game.Rewards;
using Game.Tracking;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;
using UnityEngine;

namespace Game.Shop
{
    /// <summary>
    /// Sells one pack in a Shop-style row outside the Shop, such as a pack offer popup or the revive offer: draws its
    /// rewards and store price, reports <c>iap_show</c> and <c>iap_click</c> with show type <c>pack</c>, connects the
    /// store when needed and buys the pack, whose rewards fly from the row. The remove-ads reward is not listed: the
    /// popup's art shows it. Started and stopped with its screen; main thread only.
    /// </summary>
    public sealed class PackOfferRow
    {
        private readonly ShopPackView _view;
        private readonly IAPPack _pack;
        private readonly Services _services;
        private readonly Func<string> _placement;
        private readonly string _earnPlacement;
        private CancellationToken _lifetime;
        private bool _active;
        private bool _purchasing;
        private bool _blocked;
        private bool _tracked;

        public PackOfferRow(ShopPackView view, IAPPack pack, Services services, Func<string> placement,
            string earnPlacement = null)
        {
            _view = view ? view : throw new ArgumentNullException(nameof(view));
            _pack = pack ? pack : throw new ArgumentNullException(nameof(pack));
            _services = services ?? throw new ArgumentNullException(nameof(services));
            _placement = placement ?? (() => string.Empty);
            _earnPlacement = earnPlacement;
        }

        /// <summary>The pack was bought here; its rewards are saved and flying.</summary>
        public event Action Bought;

        /// <summary>The pack has nothing left to sell, bought here, elsewhere or restored.</summary>
        public event Action SoldOut;

        /// <summary><see cref="IsPurchasing"/> changed; raised after <see cref="Bought"/> when the purchase paid.</summary>
        public event Action PurchasingChanged;

        public IAPPack Pack => _pack;

        /// <summary>Null once the pack is sold out: the service lists only packs that can still be bought.</summary>
        public IAPPackOffer Offer =>
            _services.Packs.GetOffers().FirstOrDefault(offer => offer.Pack.Id == _pack.Id);

        /// <summary>True while a purchase this row started is still running, until its result is known.</summary>
        public bool IsPurchasing => _purchasing;

        /// <param name="shown">False for a row still out of sight; call <see cref="TrackShown"/> once it shows.</param>
        public void Start(CancellationToken lifetime, bool shown = true)
        {
            if (_active)
            {
                return;
            }

            _active = true;
            _tracked = false;
            _lifetime = lifetime;
            _view.PurchaseRequested += OnPurchaseRequested;
            _services.Iap.Changed += OnIAPChanged;
            _services.Packs.Changed += OnPackChanged;
            Render();
            if (shown)
            {
                TrackShown();
            }

            EnsureStoreReady();
        }

        /// <summary>Reports <c>iap_show</c>, once per start.</summary>
        public void TrackShown()
        {
            if (!_active || _tracked)
            {
                return;
            }

            _tracked = true;
            _services.Tracking?.TrackShow(_placement(), IapPromotionTracking.PackShowType, _pack.Id);
        }

        public void Stop()
        {
            if (!_active)
            {
                return;
            }

            _active = false;
            _view.PurchaseRequested -= OnPurchaseRequested;
            _services.Iap.Changed -= OnIAPChanged;
            _services.Packs.Changed -= OnPackChanged;
        }

        /// <summary>Turns the buy button off while the screen around it is busy, such as closing.</summary>
        public void SetBlocked(bool blocked)
        {
            _blocked = blocked;
            Render();
        }

        private async void EnsureStoreReady()
        {
            IAPServiceState state = _services.Iap.Current.State;
            if (state == IAPServiceState.Ready || state == IAPServiceState.Initializing ||
                (state == IAPServiceState.Degraded && _services.Iap.Current.CanPurchase))
            {
                return;
            }

            try
            {
                await _services.Iap.InitializeAsync(_lifetime);
            }
            catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _services.Log.Error("Connecting to the store for a pack offer failed.", exception);
            }
        }

        private async void OnPurchaseRequested(string packId)
        {
            IAPPackOffer offer = Offer;
            if (_purchasing || _blocked || offer == null)
            {
                return;
            }

            _services.Tracking?.TrackClick(_placement(), IapPromotionTracking.PackShowType, _pack.Id,
                offer.ProductId, _earnPlacement);
            _purchasing = true;
            Render();
            PurchasingChanged?.Invoke();
            bool bought = false;
            try
            {
                IAPPurchaseResult result = _services.Purchases != null
                    ? await _services.Purchases.PurchaseAsync(offer.ProductId, (RectTransform)_view.transform,
                        _lifetime)
                    : await _services.Iap.PurchaseAsync(offer.ProductId, _lifetime);
                bought = result.Status == IAPPurchaseStatus.Succeeded;
            }
            catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _services.Log.Error($"Buying pack '{_pack.Id}' failed.", exception);
            }
            finally
            {
                _purchasing = false;
                Render();
            }

            if (bought && _active)
            {
                Bought?.Invoke();
            }

            PurchasingChanged?.Invoke();
        }

        private void OnIAPChanged(IAPServiceSnapshot snapshot) => Render();

        private void OnPackChanged(IAPPack pack)
        {
            if (Offer == null)
            {
                SoldOut?.Invoke();
                return;
            }

            Render();
        }

        private void Render()
        {
            IAPPackOffer offer = _active ? Offer : null;
            if (offer == null)
            {
                return;
            }

            IAPServiceSnapshot snapshot = _services.Iap.Current;
            bool available = snapshot.TryGetProduct(offer.ProductId, out IAPProductSnapshot product) &&
                product.Availability == IAPProductAvailability.Available;
            bool claim = offer.IsClaimable;
            _view.Show(new ShopPackItem
            {
                PackId = _pack.Id,
                Style = _pack.ShopStyle,
                Icon = _pack.Icon,
                RewardItems = Rewards().ToList(),
                Title = available ? product.Title : string.Empty,
                Rewards = string.Empty,
                Price = claim ? _services.Localization.Get(ShopPresenter.ClaimKey, "Claim")
                    : available ? product.LocalizedPrice
                    : _services.Localization.Get("ui.shop.price.unavailable", "Price unavailable"),
                IsInteractable = !_purchasing && !_blocked && (claim || (snapshot.CanPurchase && available &&
                    !snapshot.HasActivePurchase(offer.ProductId))),
                IsBusy = _purchasing,
                IsClaim = claim,
            });
        }

        private IEnumerable<ShopRewardItem> Rewards() => _pack.Rewards
            .Where(reward => reward.Kind != AdRemovalReward.Kind)
            .Select(reward => new ShopRewardItem
            {
                Kind = reward.Kind,
                Amount = reward.Amount,
                Icon = _services.Icons != null ? _services.Icons.IconOf(reward) : reward.Icon,
                IsCurrency = _services.Rewards != null && _services.Rewards.CurrencyIds.Contains(reward.Kind),
            });

        /// <summary>What a pack row needs from the route's services.</summary>
        public sealed class Services
        {
            public Services(IIAPService iap, IAPPackService packs, ILocalizationService localization, ILogService log,
                IapPromotionTracking tracking = null, RewardsConfig rewards = null, RewardIcons icons = null,
                IAPPackPurchases purchases = null)
            {
                Iap = iap ?? throw new ArgumentNullException(nameof(iap));
                Packs = packs ?? throw new ArgumentNullException(nameof(packs));
                Localization = localization ?? throw new ArgumentNullException(nameof(localization));
                Log = log?.For<PackOfferRow>() ?? throw new ArgumentNullException(nameof(log));
                Tracking = tracking;
                Rewards = rewards;
                Icons = icons;
                Purchases = purchases;
            }

            public IIAPService Iap { get; }
            public IAPPackService Packs { get; }
            public ILocalizationService Localization { get; }
            public ILogService Log { get; }
            public IapPromotionTracking Tracking { get; }
            public RewardsConfig Rewards { get; }
            public RewardIcons Icons { get; }
            public IAPPackPurchases Purchases { get; }

            /// <summary>The route's services, or null when it sells no packs (no IAP or pack processor).</summary>
            public static Services From(IServiceProvider provider)
            {
                IIAPService iap = provider.GetService<IIAPService>();
                IAPPackService packs = provider.GetService<IAPPackService>();
                if (iap == null || packs == null)
                {
                    return null;
                }

                return new Services(iap, packs, provider.GetRequiredService<ILocalizationService>(),
                    provider.GetRequiredService<ILogService>(), provider.GetService<IapPromotionTracking>(),
                    provider.GetService<RewardsConfig>(), provider.GetService<RewardIcons>(),
                    provider.GetService<IAPPackPurchases>());
            }
        }
    }
}
