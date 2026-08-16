using System;

namespace UnityArchitect.Systems.Advertising
{
    public sealed class AdvertisingConsentSnapshot
    {
        public bool IsInitialized { get; }
        public bool IsDegraded { get; }
        public AdvertisingConsentStatus Status { get; }
        public string LastError { get; }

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
            string lastError = "")
        {
            if (!Enum.IsDefined(typeof(AdvertisingConsentStatus), status))
            {
                throw new ArgumentOutOfRangeException(nameof(status));
            }

            IsInitialized = isInitialized;
            IsDegraded = isDegraded;
            Status = status;
            LastError = lastError?.Trim() ?? string.Empty;
        }

        public static AdvertisingConsentSnapshot Uninitialized()
        {
            return new AdvertisingConsentSnapshot(
                false,
                false,
                AdvertisingConsentStatus.Unknown);
        }
    }
}
