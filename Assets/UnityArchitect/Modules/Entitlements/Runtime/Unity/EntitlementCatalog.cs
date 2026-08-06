using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.Entitlements;

namespace UnityArchitect.Platforms.Unity.Entitlements
{
    [Serializable]
    public sealed class EntitlementEntry
    {
        [SerializeField]
        private string id;

        public string Id => id;

        internal EntitlementDefinition CreateDefinition()
        {
            return new EntitlementDefinition(id);
        }

        internal void Validate()
        {
            EntitlementId.Require(id, nameof(id));
        }
    }

    [CreateAssetMenu(
        fileName = "EntitlementCatalog",
        menuName = "Unity Architect/Entitlements/Catalog")]
    public sealed class EntitlementCatalog :
        ScriptableObject,
        IEntitlementCatalog
    {
        [SerializeField]
        private EntitlementEntry[] entries =
            Array.Empty<EntitlementEntry>();

        private IReadOnlyList<EntitlementDefinition> _cachedDefinitions;

        public IReadOnlyList<EntitlementEntry> Entries =>
            entries ?? Array.Empty<EntitlementEntry>();

        IReadOnlyList<EntitlementDefinition>
            IEntitlementCatalog.Entitlements => GetDefinitions();

        public IReadOnlyList<EntitlementDefinition> GetDefinitions()
        {
            Validate();

            if (_cachedDefinitions != null)
            {
                return _cachedDefinitions;
            }

            var definitions =
                new EntitlementDefinition[entries.Length];

            for (int index = 0; index < entries.Length; index++)
            {
                definitions[index] = entries[index].CreateDefinition();
            }

            _cachedDefinitions = Array.AsReadOnly(definitions);
            return _cachedDefinitions;
        }

        public bool Contains(string entitlementId)
        {
            if (string.IsNullOrWhiteSpace(entitlementId) || entries == null)
            {
                return false;
            }

            string normalized = entitlementId.Trim();

            for (int index = 0; index < entries.Length; index++)
            {
                EntitlementEntry entry = entries[index];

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
            if (entries == null || entries.Length == 0)
            {
                throw new InvalidOperationException(
                    $"Entitlement catalog '{name}' requires at least one entry.");
            }

            var ids = new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < entries.Length; index++)
            {
                EntitlementEntry entry = entries[index]
                    ?? throw new InvalidOperationException(
                        $"Entitlement catalog '{name}' entry at index {index} is missing.");

                entry.Validate();

                if (!ids.Add(entry.Id))
                {
                    throw new InvalidOperationException(
                        $"Entitlement catalog '{name}' contains duplicate id '{entry.Id}'.");
                }
            }
        }

        private void OnValidate()
        {
            _cachedDefinitions = null;
        }
    }
}
