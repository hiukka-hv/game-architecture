using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Entitlements
{
    public sealed class EntitlementProviderSnapshot
    {
        public bool IsInitialized { get; }
        public bool IsDegraded { get; }
        public IReadOnlyList<EntitlementRecord> Records { get; }
        public string LastError { get; }

        public EntitlementProviderSnapshot(
            bool isInitialized,
            bool isDegraded,
            IReadOnlyList<EntitlementRecord> records,
            string lastError = null)
        {
            IsInitialized = isInitialized;
            IsDegraded = isDegraded;
            Records = EntitlementSnapshotCopy.Records(records);
            LastError = lastError ?? string.Empty;
        }

        public static EntitlementProviderSnapshot Uninitialized()
        {
            return new EntitlementProviderSnapshot(
                false,
                false,
                Array.Empty<EntitlementRecord>());
        }
    }

    public sealed class EntitlementServiceSnapshot
    {
        public EntitlementServiceState State { get; }
        public IReadOnlyList<EntitlementRecord> Records { get; }
        public string LastError { get; }

        public EntitlementServiceSnapshot(
            EntitlementServiceState state,
            IReadOnlyList<EntitlementRecord> records,
            string lastError = null)
        {
            if (!Enum.IsDefined(typeof(EntitlementServiceState), state))
            {
                throw new ArgumentOutOfRangeException(nameof(state));
            }

            State = state;
            Records = EntitlementSnapshotCopy.Records(records);
            LastError = lastError ?? string.Empty;
        }

        public bool TryGet(
            string entitlementId,
            out EntitlementRecord record)
        {
            record = null;

            if (string.IsNullOrWhiteSpace(entitlementId))
            {
                return false;
            }

            string normalized = entitlementId.Trim();

            for (int index = 0; index < Records.Count; index++)
            {
                EntitlementRecord candidate = Records[index];

                if (string.Equals(
                        candidate.Id,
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

    internal static class EntitlementSnapshotCopy
    {
        public static IReadOnlyList<EntitlementRecord> Records(
            IReadOnlyList<EntitlementRecord> records)
        {
            if (records == null || records.Count == 0)
            {
                return Array.Empty<EntitlementRecord>();
            }

            var copy = new EntitlementRecord[records.Count];

            for (int index = 0; index < records.Count; index++)
            {
                copy[index] = records[index]
                    ?? throw new ArgumentException(
                        $"Entitlement record at index {index} is null.",
                        nameof(records));
            }

            return Array.AsReadOnly(copy);
        }
    }
}
