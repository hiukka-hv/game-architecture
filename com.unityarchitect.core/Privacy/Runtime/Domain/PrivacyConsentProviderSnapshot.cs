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
            return new PrivacyConsentProviderSnapshot(false, false, Array.Empty<PrivacyConsentRecord>());
        }
    }
}
