using System.Globalization;

namespace Game.Rewards
{
    /// <summary>How a balance is written: in full (12,500) or, from a threshold up, shortened (12.5K, 1.2M, 3B).</summary>
    public static class WalletAmountFormat
    {
        private static readonly (long Unit, string Suffix)[] Units =
        {
            (1_000_000_000L, "B"), (1_000_000L, "M"), (1_000L, "K")
        };

        /// <param name="compactFrom">Amounts from this value up are shortened; 0 writes every amount in full.</param>
        public static string Format(long amount, long compactFrom)
        {
            if (compactFrom <= 0 || amount < compactFrom)
            {
                return amount.ToString("N0", CultureInfo.InvariantCulture);
            }

            foreach ((long unit, string suffix) in Units)
            {
                if (amount >= unit)
                {
                    // One decimal, cut rather than rounded, so 12,999 never reads as 13K.
                    decimal value = decimal.Truncate(amount * 10m / unit) / 10m;
                    return value.ToString("0.#", CultureInfo.InvariantCulture) + suffix;
                }
            }

            return amount.ToString("N0", CultureInfo.InvariantCulture);
        }
    }
}
