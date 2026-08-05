using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.FeatureFlags
{
    [CreateAssetMenu(
        fileName = "FeatureFlagConfig",
        menuName = "Unity Architect/Feature Flags/Feature Flag Config")]
    public sealed class FeatureFlagConfig : ScriptableObject
    {
        [SerializeField]
        private FeatureFlagEntry[] flags = Array.Empty<FeatureFlagEntry>();

        public IReadOnlyDictionary<string, bool> CreateDefaults()
        {
            Dictionary<string, bool> defaults =
                new Dictionary<string, bool>(StringComparer.Ordinal);
            FeatureFlagEntry[] source =
                flags ?? Array.Empty<FeatureFlagEntry>();

            for (int index = 0; index < source.Length; index++)
            {
                FeatureFlagEntry entry = source[index];
                if (entry == null)
                {
                    throw new InvalidOperationException(
                        $"Feature flag entry {index} is null.");
                }

                if (string.IsNullOrWhiteSpace(entry.key))
                {
                    throw new InvalidOperationException(
                        $"Feature flag entry {index} has an empty key.");
                }

                string key = entry.key.Trim();
                if (defaults.ContainsKey(key))
                {
                    throw new InvalidOperationException(
                        $"Feature flag key '{key}' is registered more than once.");
                }

                defaults.Add(key, entry.defaultValue);
            }

            return new ReadOnlyDictionary<string, bool>(defaults);
        }

        public void Validate()
        {
            CreateDefaults();
        }

        [Serializable]
        private sealed class FeatureFlagEntry
        {
            public string key = string.Empty;
            public bool defaultValue = false;

            [TextArea]
            public string description = string.Empty;
        }
    }
}
