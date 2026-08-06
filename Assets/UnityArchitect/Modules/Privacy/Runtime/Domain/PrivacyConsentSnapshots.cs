using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Privacy
{
    public sealed class PrivacyConsentProviderSnapshot
    {
        public bool IsInitialized { get; }
        public bool IsDegraded { get; }
        public IReadOnlyList<PrivacyConsentRecord> Records { get; }
        public string LastError { get; }

        public PrivacyConsentProviderSnapshot(
            bool isInitialized,
            bool isDegraded,
            IReadOnlyList<PrivacyConsentRecord> records,
            string lastError = null)
        {
            IsInitialized = isInitialized;
            IsDegraded = isDegraded;
            Records = PrivacyConsentSnapshotCopy.Records(records);
            LastError = lastError ?? string.Empty;
        }

        public static PrivacyConsentProviderSnapshot Uninitialized()
        {
            return new PrivacyConsentProviderSnapshot(
                false,
                false,
                Array.Empty<PrivacyConsentRecord>());
        }
    }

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
            if (!Enum.IsDefined(
                    typeof(PrivacyConsentServiceState),
                    state))
            {
                throw new ArgumentOutOfRangeException(nameof(state));
            }

            State = state;
            Records = PrivacyConsentSnapshotCopy.Records(records);
            LastError = lastError ?? string.Empty;
        }

        public bool TryGet(
            string purposeId,
            out PrivacyConsentRecord record)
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

                if (string.Equals(
                        candidate.PurposeId,
                        normalized,
                        StringComparison.Ordinal))
                {
                    record = candidate;
                    return true;
                }
            }

            return false;
        }
    }

    internal static class PrivacyConsentSnapshotCopy
    {
        public static IReadOnlyList<PrivacyConsentRecord> Records(
            IReadOnlyList<PrivacyConsentRecord> records)
        {
            if (records == null || records.Count == 0)
            {
                return Array.Empty<PrivacyConsentRecord>();
            }

            var copy = new PrivacyConsentRecord[records.Count];

            for (int index = 0; index < records.Count; index++)
            {
                copy[index] = records[index]
                    ?? throw new ArgumentException(
                        $"Privacy consent record at index {index} is null.",
                        nameof(records));
            }

            return Array.AsReadOnly(copy);
        }
    }
}
