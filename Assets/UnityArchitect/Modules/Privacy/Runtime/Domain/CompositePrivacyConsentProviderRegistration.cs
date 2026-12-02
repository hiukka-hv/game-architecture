using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Privacy
{
    public sealed class CompositePrivacyConsentProviderRegistration
    {
        public IPrivacyConsentProvider Provider { get; }
        public IReadOnlyList<PrivacyConsentDefinition> Purposes { get; }
        public bool CanPresentConsentUi { get; }

        public CompositePrivacyConsentProviderRegistration(
            IPrivacyConsentProvider provider,
            IReadOnlyList<PrivacyConsentDefinition> purposes)
            : this(provider, purposes, true)
        {
        }

        public CompositePrivacyConsentProviderRegistration(
            IPrivacyConsentProvider provider,
            IReadOnlyList<PrivacyConsentDefinition> purposes,
            bool canPresentConsentUi)
        {
            Provider = provider
                ?? throw new ArgumentNullException(nameof(provider));

            if (purposes == null || purposes.Count == 0)
            {
                throw new ArgumentException(
                    "A composite Privacy provider registration requires " +
                    "at least one purpose.",
                    nameof(purposes));
            }

            var copy = new PrivacyConsentDefinition[purposes.Count];
            var ids = new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < purposes.Count; index++)
            {
                PrivacyConsentDefinition purpose = purposes[index]
                    ?? throw new ArgumentException(
                        $"Privacy purpose at index {index} is missing.",
                        nameof(purposes));

                if (!ids.Add(purpose.Id))
                {
                    throw new ArgumentException(
                        $"Privacy purpose '{purpose.Id}' is duplicated in " +
                        "one composite registration.",
                        nameof(purposes));
                }

                copy[index] = purpose;
            }

            Purposes = Array.AsReadOnly(copy);
            CanPresentConsentUi = canPresentConsentUi;
        }
    }
}
