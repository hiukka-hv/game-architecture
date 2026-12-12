using System;
using System.Text.RegularExpressions;

namespace Game.Rewards
{
    /// <summary>
    /// One thing a player receives: a kind and an amount. A kind is a lowercase snake_case id owned by the feature
    /// that handles it (<c>coin</c>, <c>booster_shuffle</c>); the template keeps no list of kinds.
    /// </summary>
    [Serializable]
    public sealed class RewardItem
    {
        private static readonly Regex KindPattern = new Regex("^[a-z][a-z0-9_]*$");

        public RewardItem(string kind, long amount)
        {
            Kind = RequireKind(kind);
            if (amount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), "A reward amount must be positive.");
            }

            Amount = amount;
        }

        public string Kind { get; }
        public long Amount { get; }

        public static string RequireKind(string kind)
        {
            if (string.IsNullOrEmpty(kind) || !KindPattern.IsMatch(kind))
            {
                throw new ArgumentException($"'{kind}' is not a reward kind: use lowercase snake_case ids " +
                    "such as coin or booster_shuffle.", nameof(kind));
            }

            return kind;
        }

        public override string ToString() => $"{Amount} {Kind}";
    }
}
