using System;
using System.Globalization;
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

        public string Currency => currency;

        public void ShowBalance(long amount)
        {
            ResolveText().SetLiteralText(amount.ToString("N0", CultureInfo.InvariantCulture));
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
