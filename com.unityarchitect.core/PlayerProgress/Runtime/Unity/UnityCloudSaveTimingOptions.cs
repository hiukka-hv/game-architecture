using System;

namespace UnityArchitect.Platforms.Unity.PlayerProgress
{
    /// <summary>Captured deadlines and request observation cadence for Unity Cloud Save.</summary>
    public sealed class UnityCloudSaveTimingOptions
    {
        public const int DefaultReadTimeoutSeconds = 30;
        public const int DefaultUploadTimeoutSeconds = 30;
        public const int DefaultPollIntervalMilliseconds = 100;

        public UnityCloudSaveTimingOptions(
            int readTimeoutSeconds = DefaultReadTimeoutSeconds,
            int uploadTimeoutSeconds = DefaultUploadTimeoutSeconds,
            int pollIntervalMilliseconds = DefaultPollIntervalMilliseconds)
        {
            if (readTimeoutSeconds <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(readTimeoutSeconds));
            }
            if (uploadTimeoutSeconds <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(uploadTimeoutSeconds));
            }
            if (pollIntervalMilliseconds <= 0 ||
                pollIntervalMilliseconds > (long)readTimeoutSeconds * 1000 ||
                pollIntervalMilliseconds > (long)uploadTimeoutSeconds * 1000)
            {
                throw new ArgumentOutOfRangeException(nameof(pollIntervalMilliseconds),
                    "Polling must be positive and cannot exceed either deadline.");
            }
            ReadTimeout = TimeSpan.FromSeconds(readTimeoutSeconds);
            UploadTimeout = TimeSpan.FromSeconds(uploadTimeoutSeconds);
            PollInterval = TimeSpan.FromMilliseconds(pollIntervalMilliseconds);
        }

        public TimeSpan ReadTimeout { get; }
        public TimeSpan UploadTimeout { get; }
        public TimeSpan PollInterval { get; }
    }
}
