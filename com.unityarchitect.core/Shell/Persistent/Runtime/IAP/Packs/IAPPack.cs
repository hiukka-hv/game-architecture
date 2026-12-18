using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Game.Rewards;
using UnityEngine;
using UnityArchitect.Platforms.Unity.IAP;

namespace Game.Persistent.IAP
{
    /// <summary>
    /// What one store product gives: its rewards, how many times it can be bought and an optional sale, when a
    /// cheaper sale product replaces it between two UTC times. Read-only at runtime; listed in an
    /// <see cref="IAPPackCatalog"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "IAPPack", menuName = "Game/IAP/Pack")]
    public sealed class IAPPack : ScriptableObject
    {
        public const string SaleTimeFormat = "yyyy-MM-dd HH:mm";
        private const string MarkerPrefix = "iap_pack_";

        [SerializeField, Tooltip("Lowercase snake_case id used in saves and analytics, e.g. coins_small.")]
        private string id;

        [SerializeField]
        private IAPProductReference product;

        [SerializeField, Min(0), Tooltip("How many times the pack can be bought; 0 means no limit.")]
        private int purchaseLimit;

        [SerializeField]
        private List<RewardEntry> rewards = new List<RewardEntry> { new RewardEntry() };

        [SerializeField, Tooltip("Packs that include this one: once any of them was bought this pack is no " +
            "longer sold, such as a plain ad removal once a bigger pack with it is owned.")]
        private List<IAPPack> replacedBy = new List<IAPPack>();

        [Header("Shop")]
        [SerializeField, Tooltip("Listed in the Shop. Turn off for a pack sold only elsewhere, such as an offer " +
            "popup; it is still bought, restored and paid the same way.")]
        private bool soldInShop = true;

        [SerializeField, Tooltip("The pack's art in the Shop, such as a coin pile; empty shows none.")]
        private Sprite icon;

        [SerializeField, Tooltip("The Shop row this pack is drawn with, such as coins or starter_pack; empty uses " +
            "the Shop's default row.")]
        private string shopStyle;

        [Header("Sale")]
        [SerializeField, Tooltip("Sold instead of the product while the sale runs; leave empty for no sale.")]
        private IAPProductReference saleProduct;

        [SerializeField, Tooltip("UTC start, " + SaleTimeFormat + ".")]
        private string saleStartsUtc;

        [SerializeField, Tooltip("UTC end, " + SaleTimeFormat + ".")]
        private string saleEndsUtc;

        public string Id => id;
        public string ProductId => product.ProductId;
        public string SaleProductId => saleProduct.IsAssigned ? saleProduct.ProductId : null;
        public int PurchaseLimit => purchaseLimit;
        public IReadOnlyList<RewardEntry> Rewards => rewards;
        public IReadOnlyList<IAPPack> ReplacedBy => replacedBy ?? (IReadOnlyList<IAPPack>)Array.Empty<IAPPack>();
        public Sprite Icon => icon;
        public bool SoldInShop
        {
            get => soldInShop;
            internal set => soldInShop = value;
        }

        public string ShopStyle => shopStyle ?? string.Empty;

        /// <summary>The reward kind that counts a purchase of this pack; granted with the pack's rewards.</summary>
        public string PurchaseKind => MarkerPrefix + id;

        public DateTimeOffset SaleStarts => ParseUtc(saleStartsUtc);
        public DateTimeOffset SaleEnds => ParseUtc(saleEndsUtc);

        public bool IsOnSale(DateTimeOffset utcNow) =>
            SaleProductId != null && utcNow >= SaleStarts && utcNow < SaleEnds;

        public bool Sells(string productId) =>
            string.Equals(productId, ProductId, StringComparison.Ordinal)
            || (SaleProductId != null && string.Equals(productId, SaleProductId, StringComparison.Ordinal));

        public IEnumerable<RewardItem> ToItems() =>
            rewards.Select(reward => reward.ToItem()).Append(new RewardItem(PurchaseKind, 1));

        public void Validate()
        {
            RewardItem.RequireKind(id);
            product.RequireProductId();
            if (rewards == null || rewards.Count == 0 || rewards.Any(reward => reward == null))
            {
                throw new InvalidOperationException($"IAP pack '{id}' needs at least one reward.");
            }

            foreach (RewardEntry reward in rewards)
            {
                reward.ToItem();
            }

            if (SaleProductId == null)
            {
                return;
            }

            if (SaleProductId == ProductId)
            {
                throw new InvalidOperationException($"IAP pack '{id}' sells the same product on sale.");
            }

            if (SaleStarts >= SaleEnds)
            {
                throw new InvalidOperationException($"IAP pack '{id}' needs a sale start before its end, " +
                    $"both as {SaleTimeFormat} UTC.");
            }
        }

        private static DateTimeOffset ParseUtc(string value) =>
            DateTime.TryParseExact(value, SaleTimeFormat, CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime parsed)
                ? new DateTimeOffset(parsed, TimeSpan.Zero)
                : DateTimeOffset.MinValue;

#if UNITY_EDITOR
        /// <summary>Sets the packs that replace this one, for tests and tools.</summary>
        public void SetReplacedBy(params IAPPack[] packs) => replacedBy = packs.ToList();

        /// <summary>Builds a pack in memory for tests and tools.</summary>
        public static IAPPack Create(string id, string productId, int purchaseLimit, IEnumerable<RewardEntry> rewards,
            string saleProductId = null, string saleStartsUtc = null, string saleEndsUtc = null,
            string shopStyle = null)
        {
            var pack = CreateInstance<IAPPack>();
            pack.name = id;
            pack.id = id;
            pack.product = new IAPProductReference(productId);
            pack.purchaseLimit = purchaseLimit;
            pack.rewards = rewards.ToList();
            pack.saleProduct = saleProductId == null ? default : new IAPProductReference(saleProductId);
            pack.saleStartsUtc = saleStartsUtc;
            pack.saleEndsUtc = saleEndsUtc;
            pack.shopStyle = shopStyle;
            pack.replacedBy = new List<IAPPack>();
            pack.hideFlags = HideFlags.DontSave;
            return pack;
        }
#endif
    }
}
