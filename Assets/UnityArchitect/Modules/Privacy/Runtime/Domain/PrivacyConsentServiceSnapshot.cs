using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Privacy
{
    public sealed class PrivacyConsentServiceSnapshot
    {
        public PrivacyConsentServiceState State { get; }
        public IReadOnlyList<PrivacyConsentRecord> Records { get; }
        public string LastError { get; }

        public PrivacyConsentServiceSnapshot(
            PrivacyConsentServiceState state,
            IReadOnlyList<PrivacyConsentRecord> records,
            string lastError = null)
        {
            if (!Enum.IsDefined(typeof(PrivacyConsentServiceState), state))
            {
                throw new ArgumentOutOfRangeException(nameof(state));
            }

            State = state;
            Records = PrivacyConsentSnapshotCopy.Records(records);
            LastError = lastError ?? string.Empty;
        }

        public bool TryGet(string purposeId, out PrivacyConsentRecord record)
        {
            record = null;

            if (string.IsNullOrWhiteSpace(purposeId))
            {
                return false;
            }

            string normalized = purposeId.Trim();

            for (int index = 0; index < Records.Count; index++)
            {
                PrivacyConsentRecord candidate = Records[index];

                if (string.Equals(candidate.PurposeId, normalized, StringComparison.Ordinal))
                {
                    record = candidate;
                    return true;
                }
            }

            return false;
        }
    }
}
