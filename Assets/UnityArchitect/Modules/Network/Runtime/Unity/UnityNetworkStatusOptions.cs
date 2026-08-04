using System;

namespace UnityArchitect.Platforms.Unity.Network
{
    public readonly struct UnityNetworkStatusOptions
    {
        private static readonly TimeSpan DefaultPollInterval =
            TimeSpan.FromSeconds(1d);

        public static UnityNetworkStatusOptions Default =>
            new UnityNetworkStatusOptions(DefaultPollInterval);

        public TimeSpan PollInterval { get; }

        public UnityNetworkStatusOptions(TimeSpan pollInterval)
        {
            if (pollInterval <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(pollInterval),
                    "Network polling interval must be greater than zero.");
            }

            PollInterval = pollInterval;
        }

        internal double GetPollIntervalSeconds()
        {
            if (PollInterval <= TimeSpan.Zero)
            {
                throw new InvalidOperationException(
                    "Network status options must be initialized.");
            }

            return PollInterval.TotalSeconds;
        }
    }
}
