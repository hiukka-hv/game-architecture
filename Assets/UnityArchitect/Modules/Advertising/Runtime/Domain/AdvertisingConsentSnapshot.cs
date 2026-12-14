using System;

namespace UnityArchitect.Systems.Advertising
{
    public sealed class AdvertisingConsentSnapshot
    {
        public bool IsInitialized { get; }
        public bool IsDegraded { get; }
        public AdvertisingConsentStatus Status { get; }
        public string LastError { get; }

        /// <summary>Whether the player must be offered a way to change consent (GDPR regions).</summary>
        public bool IsPrivacyOptionsRequired { get; }

        public bool CanInitializeAdvertising =>
            IsInitialized &&
            !IsDegraded &&
            (Status == AdvertisingConsentStatus.NotRequired ||
             Status == AdvertisingConsentStatus.Obtained ||
             Status == AdvertisingConsentStatus.Denied);

        public AdvertisingConsentSnapshot(
            bool isInitialized,
            bool isDegraded,
            AdvertisingConsentStatus status,
            string lastError = "",
            bool isPrivacyOptionsRequired = false)
        {
            if (!Enum.IsDefined(typeof(AdvertisingConsentStatus), status))
            {
                throw new ArgumentOutOfRangeException(nameof(status));
            }

            IsInitialized = isInitialized;
            IsDegraded = isDegraded;
            Status = status;
            LastError = lastError?.Trim() ?? string.Empty;
            IsPrivacyOptionsRequired = isPrivacyOptionsRequired;
        }

        public static AdvertisingConsentSnapshot Uninitialized()
        {
            return new AdvertisingConsentSnapshot(false, false, AdvertisingConsentStatus.Unknown);
        }
    }
}
