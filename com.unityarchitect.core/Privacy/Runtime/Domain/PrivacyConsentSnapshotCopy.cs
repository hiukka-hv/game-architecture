using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Privacy
{
    internal static class PrivacyConsentSnapshotCopy
    {
        public static IReadOnlyList<PrivacyConsentRecord> Records(IReadOnlyList<PrivacyConsentRecord> records)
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
