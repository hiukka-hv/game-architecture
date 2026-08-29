using System;
using UnityEngine;
using UnityArchitect.Systems.Privacy;

namespace UnityArchitect.Platforms.Unity.Privacy
{
    [Serializable]
    public struct PrivacyPurposeReference
    {
        [SerializeField]
        private PrivacyConsentCatalog catalog;

        [SerializeField]
        private string purposeId;

        public PrivacyConsentCatalog Catalog => catalog;
        public string PurposeId => purposeId ?? string.Empty;
        public bool IsEmpty =>
            catalog == null && string.IsNullOrWhiteSpace(purposeId);

        public PrivacyPurposeReference(
            PrivacyConsentCatalog catalog,
            string purposeId)
        {
            this.catalog = catalog ??
                throw new ArgumentNullException(nameof(catalog));
            this.purposeId = PrivacyPurposeId.Require(purposeId);
            RequirePurposeId();
        }

        public string RequirePurposeId()
        {
            if (catalog == null)
            {
                throw new InvalidOperationException(
                    "Privacy purpose reference requires a Consent Catalog.");
            }

            catalog.Validate();
            string normalized = PrivacyPurposeId.Require(purposeId);

            if (!catalog.Contains(normalized))
            {
                throw new InvalidOperationException(
                    $"Privacy purpose '{normalized}' is not present in " +
                    $"catalog '{catalog.name}'.");
            }

            return normalized;
        }

        public override string ToString()
        {
            return PurposeId;
        }
    }
}
