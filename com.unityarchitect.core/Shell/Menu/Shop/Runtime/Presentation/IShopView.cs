using System;
using System.Collections.Generic;
using UnityArchitect.Platforms.Unity.MVP;
using UnityEngine;

namespace Game.Shop
{
    /// <summary>One reward of a pack as the Shop draws it.</summary>
    public sealed class ShopRewardItem
    {
        public string Kind;
        public long Amount;

        /// <summary>The kind's icon; null when no config or handler has one.</summary>
        public Sprite Icon;

        /// <summary>True for a currency such as coins, drawn as an amount; other kinds are drawn as a count.</summary>
        public bool IsCurrency;
    }

    /// <summary>One pack row as the Shop draws it; every text is already localized.</summary>
    public sealed class ShopPackItem
    {
        public string PackId;

        /// <summary>The row the pack is drawn with (<c>IAPPack.ShopStyle</c>); empty for the default row.</summary>
        public string Style = string.Empty;

        public Sprite Icon;
        public string Title;
        public string Rewards;
        public IReadOnlyList<ShopRewardItem> RewardItems = Array.Empty<ShopRewardItem>();
        public string Price;

        /// <summary>The full price shown struck through during a sale; null when the pack is not on sale.</summary>
        public string OriginalPrice;

        /// <summary>When the sale ends, e.g. "Ends in 5h 20m"; null when the pack is not on sale.</summary>
        public string SaleEnds;

        public bool IsInteractable;
        public bool IsBusy;

        /// <summary>The player owns the pack in the store but has not got it here: the price reads Claim.</summary>
        public bool IsClaim;
    }

    public interface IShopView : IPresenterView
    {
        /// <summary>The player tapped Buy on a pack; the argument is its pack id.</summary>
        event Action<string> PurchaseRequested;

        event Action RestoreRequested;
        event Action CloseRequested;

        /// <summary>Shows these packs in order, replacing the rows shown before.</summary>
        void SetPacks(IReadOnlyList<ShopPackItem> packs);

        /// <summary>Where a reward bought from this pack's row flies from; null when the pack is not shown.</summary>
        RectTransform PackAnchor(string packId);

        void SetStatus(string value);

        void SetRestoreBusy(bool isBusy);

        void SetCloseBusy(bool isBusy);

        void SetRestoreInteractable(bool isInteractable);

        void SetCloseInteractable(bool isInteractable);
    }
}
