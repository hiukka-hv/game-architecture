using System;

namespace UnityArchitect.Systems.Advertising
{
    /// <summary>
    /// Exponential backoff shared by every ad provider gateway when a load fails.
    /// </summary>
    public static class AdvertisingRetryBackoff
    {
        /// <summary>
        /// Gets the delay before retry number <paramref name="attempt"/>: 1, 2, 4, ... seconds, capped.
        /// </summary>
        /// <param name="attempt">One-based retry attempt; values below one are treated as one.</param>
        /// <param name="maximumDelaySeconds">Upper bound for the delay.</param>
        /// <returns>Delay in seconds.</returns>
        public static double GetDelaySeconds(int attempt, double maximumDelaySeconds)
        {
            return Math.Min(Math.Pow(2d, Math.Max(0, attempt - 1)), maximumDelaySeconds);
        }
    }
}
