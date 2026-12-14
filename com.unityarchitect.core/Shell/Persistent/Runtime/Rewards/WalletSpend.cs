using System;

namespace Game.Rewards
{
    /// <summary>A saved spend: what left the wallet, why and from which screen.</summary>
    public sealed class WalletSpend
    {
        public WalletSpend(string currency, long amount, string reason, string placement)
        {
            RewardItem.RequireKind(currency);
            if (amount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), "A spend must be positive.");
            }

            if (string.IsNullOrWhiteSpace(reason))
            {
                throw new ArgumentException("A spend needs a reason.", nameof(reason));
            }

            Currency = currency;
            Amount = amount;
            Reason = reason;
            Placement = placement ?? string.Empty;
        }

        public string Currency { get; }
        public long Amount { get; }

        /// <summary>Why it was spent: a <see cref="SpendReason"/> or a feature's own lowercase reason.</summary>
        public string Reason { get; }

        /// <summary>Where the player spent it, such as <c>shop</c> or <c>gameplay</c>; empty when unknown.</summary>
        public string Placement { get; }
    }

    /// <summary>Spend reasons the template uses; they go to analytics as the spend reason.</summary>
    public static class SpendReason
    {
        public const string Use = "use";
        public const string Exchange = "exchange";
        public const string Purchase = "purchase";
        public const string Continue = "continue";

        /// <summary>QA spends from the debug popup.</summary>
        public const string Debug = "debug";
    }
}
