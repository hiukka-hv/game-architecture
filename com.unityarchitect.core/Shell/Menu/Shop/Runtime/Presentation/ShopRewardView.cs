using System;
using Game.Rewards;
using UnityArchitect.Platforms.Unity.UGUI.Presentation;
using UnityArchitect.Systems.Presentation;
using UnityEngine;

namespace Game.Shop
{
    /// <summary>
    /// One reward inside a Shop row: the kind's icon and its amount, a currency as a number (4400) and any other
    /// kind as a count (x1). Created by <see cref="ShopPackView"/> from its reward template.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShopRewardView : MonoBehaviour
    {
        [SerializeField]
        private UGuiImageSlot icon;

        [SerializeField, Tooltip("The amount label; it must implement IUiTextContent.")]
        private MonoBehaviour amountText;

        [SerializeField, Min(0), Tooltip("Currency amounts from this value up are shortened; 0 shows them in full.")]
        private long compactFrom;

        public void Show(ShopRewardItem item)
        {
            if (item == null)
            {
                throw new ArgumentNullException(nameof(item));
            }

            if (icon != null)
            {
                icon.Set(item.Icon);
            }

            Text().SetLiteralText(AmountText(item, compactFrom));
        }

        public void ValidateConfiguration() => Text();

        /// <summary>How a reward's amount reads: a currency as a number, any other kind as a count.</summary>
        public static string AmountText(ShopRewardItem item, long compactFrom) =>
            item.IsCurrency ? WalletAmountFormat.Format(item.Amount, compactFrom) : "x" + item.Amount;

        private IUiTextContent Text() => amountText as IUiTextContent ??
            throw new InvalidOperationException($"Shop reward '{name}' needs an amount text that implements " +
                                                $"{nameof(IUiTextContent)}.");
    }
}
