using System;
using System.Collections.Generic;
using System.Linq;
using Game.Rewards;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Time;

namespace Game.Persistent.IAP
{
    /// <summary>A pack as the Shop shows it now: the product to buy and, on sale, the full-price product.</summary>
    public sealed class IAPPackOffer
    {
        public IAPPackOffer(IAPPack pack, int purchases, DateTimeOffset utcNow, bool isClaimable = false)
        {
            IsClaimable = isClaimable;
            Pack = pack ?? throw new ArgumentNullException(nameof(pack));
            Purchases = purchases;
            IsOnSale = pack.IsOnSale(utcNow);
            ProductId = IsOnSale ? pack.SaleProductId : pack.ProductId;
            SaleEnds = IsOnSale ? pack.SaleEnds : (DateTimeOffset?)null;
        }

        public IAPPack Pack { get; }
        public string ProductId { get; }
        public int Purchases { get; }
        public bool IsOnSale { get; }

        /// <summary>The full-price product shown struck through during a sale; null otherwise.</summary>
        public string OriginalProductId => IsOnSale ? Pack.ProductId : null;

        public DateTimeOffset? SaleEnds { get; }
        public bool IsSoldOut => Pack.PurchaseLimit > 0 && Purchases >= Pack.PurchaseLimit;

        /// <summary>
        /// The store says the player owns this non-consumable but this save has not paid it: the screen offers Claim
        /// instead of the price, and buying it claims it.
        /// </summary>
        public bool IsClaimable { get; }
    }

    /// <summary>
    /// Reads the catalog's packs against the player's purchases and the clock. Raises <see cref="Changed"/> after
    /// a pack purchase is saved. Singleton of the IAP services; call from the main thread.
    /// </summary>
    public sealed class IAPPackService : IDisposable
    {
        private readonly IAPPackCatalog _catalog;
        private readonly GamePlayerProgressService _progress;
        private readonly IClock _clock;
        private readonly RewardService _rewards;
        private readonly IAPPackClaims _claims;

        /// <param name="claims">The restored packs waiting to be claimed; null offers none.</param>
        public IAPPackService(IAPPackCatalog catalog, GamePlayerProgressService progress, IClock clock,
            RewardService rewards, IAPPackClaims claims = null)
        {
            _claims = claims;
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _progress = progress ?? throw new ArgumentNullException(nameof(progress));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _rewards = rewards ?? throw new ArgumentNullException(nameof(rewards));
            _rewards.Granted += OnGranted;
            if (_claims != null)
            {
                _claims.Changed += OnClaimsChanged;
            }
        }

        /// <summary>A pack purchase was saved; offers may have changed.</summary>
        public event Action<IAPPack> Changed;

        public IAPPackCatalog Catalog => _catalog;

        /// <summary>The clock the offers are read against, e.g. to show how long a sale still runs.</summary>
        public DateTimeOffset UtcNow => _clock.UtcNow;

        /// <summary>Every pack that can still be bought, in catalog order.</summary>
        public IReadOnlyList<IAPPackOffer> GetOffers()
        {
            IAPPackProgressData purchases = Purchases();
            DateTimeOffset now = _clock.UtcNow;
            return _catalog.Packs.Where(pack => pack != null)
                .Select(pack => new IAPPackOffer(pack, purchases.CountOf(pack.Id), now,
                    _claims != null && _claims.TryGetClaim(pack, out _, out _)))
                .Where(offer => !offer.IsSoldOut && !IsReplaced(offer.Pack, purchases))
                .ToList();
        }

        public int PurchasesOf(string packId) => Purchases().CountOf(packId);

        // A pack another bought pack includes is no longer sold.
        private static bool IsReplaced(IAPPack pack, IAPPackProgressData purchases) =>
            pack.ReplacedBy.Any(other => other != null && purchases.CountOf(other.Id) > 0);

        public void Dispose()
        {
            _rewards.Granted -= OnGranted;
            if (_claims != null)
            {
                _claims.Changed -= OnClaimsChanged;
            }
        }

        private void OnClaimsChanged(string productId)
        {
            IAPPack pack = _catalog.FindByProduct(productId);
            if (pack != null)
            {
                Changed?.Invoke(pack);
            }
        }

        private IAPPackProgressData Purchases() =>
            _progress.IsOpen ? IAPPackProgress.Of(_progress.Session) : new IAPPackProgressData();

        private void OnGranted(RewardGrant grant)
        {
            foreach (RewardItem item in grant.Items)
            {
                IAPPack pack = _catalog.FindByPurchaseKind(item.Kind);
                if (pack == null)
                {
                    continue;
                }

                Changed?.Invoke(pack);
                // Packs this one replaces leave the offers too, so their rows and buttons refresh.
                foreach (IAPPack replaced in _catalog.Packs.Where(other =>
                             other != null && other.ReplacedBy.Contains(pack)))
                {
                    Changed?.Invoke(replaced);
                }
            }
        }
    }
}
