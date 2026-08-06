using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.Privacy;

namespace UnityArchitect.Platforms.Unity.Privacy
{
    [Serializable]
    public sealed class PrivacyConsentEntry
    {
        [SerializeField]
        private string id;

        public string Id => id;

        internal PrivacyConsentDefinition CreateDefinition()
        {
            return new PrivacyConsentDefinition(id);
        }

        internal void Validate()
        {
            PrivacyPurposeId.Require(id, nameof(id));
        }
    }

    [CreateAssetMenu(
        fileName = "PrivacyConsentCatalog",
        menuName = "Unity Architect/Privacy/Consent Catalog")]
    public sealed class PrivacyConsentCatalog :
        ScriptableObject,
        IPrivacyConsentCatalog
    {
        [SerializeField]
        private PrivacyConsentEntry[] purposes =
            Array.Empty<PrivacyConsentEntry>();

        private IReadOnlyList<PrivacyConsentDefinition> _cachedPurposes;

        public IReadOnlyList<PrivacyConsentEntry> Purposes =>
            purposes ?? Array.Empty<PrivacyConsentEntry>();

        IReadOnlyList<PrivacyConsentDefinition>
            IPrivacyConsentCatalog.Purposes => GetPurposes();

        public IReadOnlyList<PrivacyConsentDefinition> GetPurposes()
        {
            Validate();

            if (_cachedPurposes != null)
            {
                return _cachedPurposes;
            }

            var definitions =
                new PrivacyConsentDefinition[purposes.Length];

            for (int index = 0; index < purposes.Length; index++)
            {
                definitions[index] = purposes[index].CreateDefinition();
            }

            _cachedPurposes = Array.AsReadOnly(definitions);
            return _cachedPurposes;
        }

        public bool Contains(string purposeId)
        {
            if (string.IsNullOrWhiteSpace(purposeId) || purposes == null)
            {
                return false;
            }

            string normalized = purposeId.Trim();

            for (int index = 0; index < purposes.Length; index++)
            {
                PrivacyConsentEntry entry = purposes[index];

                if (entry != null &&
                    string.Equals(
                        entry.Id,
                        normalized,
                        StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        public void Validate()
        {
            if (purposes == null || purposes.Length == 0)
            {
                throw new InvalidOperationException(
                    $"Privacy consent catalog '{name}' requires at least one purpose.");
            }

            var ids = new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < purposes.Length; index++)
            {
                PrivacyConsentEntry entry = purposes[index]
                    ?? throw new InvalidOperationException(
                        $"Privacy consent catalog '{name}' purpose at index {index} is missing.");

                entry.Validate();

                if (!ids.Add(entry.Id))
                {
                    throw new InvalidOperationException(
                        $"Privacy consent catalog '{name}' contains duplicate purpose '{entry.Id}'.");
                }
            }
        }

        private void OnValidate()
        {
            _cachedPurposes = null;
        }
    }
}
