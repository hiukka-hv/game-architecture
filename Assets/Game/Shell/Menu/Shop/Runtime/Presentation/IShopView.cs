using System;
using System.Collections.Generic;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Shop
{
    /// <summary>One pack row as the Shop draws it; every text is already localized.</summary>
    public sealed class ShopPackItem
    {
        public string PackId;
        public string Title;
        public string Rewards;
        public string Price;

        /// <summary>The full price shown struck through during a sale; null when the pack is not on sale.</summary>
        public string OriginalPrice;

        /// <summary>When the sale ends, e.g. "Ends in 5h 20m"; null when the pack is not on sale.</summary>
        public string SaleEnds;

        public bool IsInteractable;
        public bool IsBusy;
    }

    public interface IShopView : IPresenterView
    {
        /// <summary>The player tapped Buy on a pack; the argument is its pack id.</summary>
        event Action<string> PurchaseRequested;

        event Action RestoreRequested;
        event Action CloseRequested;

        /// <summary>Shows these packs in order, replacing the rows shown before.</summary>
        void SetPacks(IReadOnlyList<ShopPackItem> packs);

        void SetStatus(string value);

        void SetRestoreBusy(bool isBusy);

        void SetCloseBusy(bool isBusy);

        void SetRestoreInteractable(bool isInteractable);

        void SetCloseInteractable(bool isInteractable);
    }
}
