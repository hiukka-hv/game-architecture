using System;
using UnityEngine;
using UnityArchitect.Systems.Presentation;

namespace Game.Rewards
{
    /// <summary>A label that shows the wallet balance of one currency, such as the coin counter on a menu.</summary>
    [DisallowMultipleComponent]
    public sealed class WalletBalanceView : MonoBehaviour, IWalletBalanceView
    {
        [SerializeField, CurrencyId]
        private string currency = "coin";

        [Tooltip("The label that shows the amount; it must implement IUiTextContent.")]
        [SerializeField]
        private MonoBehaviour amountText;

        [Tooltip("Amounts from this value up are shortened, such as 12.5K or 1.2M; 0 shows every amount in full.")]
        [SerializeField, Min(0)]
        private long compactFrom;

        [Tooltip("Where earned rewards fly to, such as the counter's icon; empty uses this counter.")]
        [SerializeField]
        private RectTransform rewardTarget;

        public string Currency => currency;

        public RectTransform Anchor => this == null || !isActiveAndEnabled ? null
            : rewardTarget != null ? rewardTarget : (RectTransform)transform;

        public void ShowBalance(long amount)
        {
            ResolveText().SetLiteralText(WalletAmountFormat.Format(amount, compactFrom));
        }

        public void ValidateConfiguration()
        {
            RewardItem.RequireKind(currency);
            _ = ResolveText();
        }

        private IUiTextContent ResolveText() => amountText as IUiTextContent ??
            throw new InvalidOperationException($"Wallet balance '{name}' needs an amount text that implements " +
                                                $"{nameof(IUiTextContent)}.");
    }
}
