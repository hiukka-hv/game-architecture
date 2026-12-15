using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Game.Persistent.IAP
{
    /// <summary>The packs the game sells, in Shop order. Each store product belongs to at most one pack.</summary>
    [CreateAssetMenu(fileName = "IAPPackCatalog", menuName = "Game/IAP/Pack Catalog")]
    public sealed class IAPPackCatalog : ScriptableObject
    {
        [SerializeField]
        private List<IAPPack> packs = new List<IAPPack>();

        public IReadOnlyList<IAPPack> Packs => packs;

        public IAPPack FindById(string packId) => Find(pack => pack.Id == packId);

        public IAPPack FindByProduct(string productId) => Find(pack => pack.Sells(productId));

        public IAPPack FindByPurchaseKind(string kind) => Find(pack => pack.PurchaseKind == kind);

        private IAPPack Find(Func<IAPPack, bool> match) => packs.FirstOrDefault(pack => pack != null && match(pack));

        public void Validate()
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var products = new HashSet<string>(StringComparer.Ordinal);
            foreach (IAPPack pack in packs)
            {
                if (pack == null)
                {
                    throw new InvalidOperationException($"IAP pack catalog '{name}' has an empty slot.");
                }

                pack.Validate();
                if (!ids.Add(pack.Id))
                {
                    throw new InvalidOperationException($"IAP pack '{pack.Id}' is listed twice.");
                }

                foreach (string productId in new[] { pack.ProductId, pack.SaleProductId }.Where(id => id != null))
                {
                    if (!products.Add(productId))
                    {
                        throw new InvalidOperationException($"Product '{productId}' is sold by two IAP packs.");
                    }
                }
            }
        }

#if UNITY_EDITOR
        /// <summary>Builds a catalog in memory for tests and tools.</summary>
        public static IAPPackCatalog Create(params IAPPack[] packs)
        {
            var catalog = CreateInstance<IAPPackCatalog>();
            catalog.packs = packs.ToList();
            catalog.hideFlags = HideFlags.DontSave;
            return catalog;
        }
#endif
    }
}
