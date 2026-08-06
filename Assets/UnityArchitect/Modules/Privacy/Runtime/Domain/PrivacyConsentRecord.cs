using System;

namespace UnityArchitect.Systems.Privacy
{
    public sealed class PrivacyConsentRecord
    {
        public string PurposeId { get; }
        public PrivacyConsentStatus Status { get; }
        public DateTimeOffset UpdatedAtUtc { get; }

        public bool CanCollect =>
            Status == PrivacyConsentStatus.Granted ||
            Status == PrivacyConsentStatus.NotRequired;

        public PrivacyConsentRecord(
            string purposeId,
            PrivacyConsentStatus status,
            DateTimeOffset updatedAtUtc)
        {
            PurposeId = PrivacyPurposeId.Require(
                purposeId,
                nameof(purposeId));

            if (!Enum.IsDefined(typeof(PrivacyConsentStatus), status))
            {
                throw new ArgumentOutOfRangeException(nameof(status));
            }

            if (updatedAtUtc.Offset != TimeSpan.Zero)
            {
                throw new ArgumentException(
                    "Privacy consent timestamps must use UTC.",
                    nameof(updatedAtUtc));
            }

            Status = status;
            UpdatedAtUtc = updatedAtUtc;
        }
    }
}
