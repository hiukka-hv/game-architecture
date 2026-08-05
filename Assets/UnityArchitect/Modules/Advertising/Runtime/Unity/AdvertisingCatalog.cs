using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    [Serializable]
    public sealed class AdvertisingPlacementEntry
    {
        [SerializeField]
        private string id;

        [SerializeField]
        private AdvertisingFormat format;

        [SerializeField]
        private string androidAdUnitId;

        [SerializeField]
        private string appleAdUnitId;

        [SerializeField]
        private bool enabled = true;

        [SerializeField]
        private bool autoPreload = true;

        [Tooltip(
            "An access policy may suppress this placement when the player " +
            "owns an ad-free entitlement. Rewarded placements normally " +
            "leave this disabled.")]
        [SerializeField]
        private bool suppressWhenAdFree = true;

        [Min(0f)]
        [SerializeField]
        private float minimumIntervalSeconds;

        [Min(0)]
        [SerializeField]
        private int maxShowsPerSession;

        public string Id => id;
        public AdvertisingFormat Format => format;
        public string AndroidAdUnitId => androidAdUnitId;
        public string AppleAdUnitId => appleAdUnitId;
        public bool Enabled => enabled;
        public bool AutoPreload => autoPreload;
        public bool SuppressWhenAdFree => suppressWhenAdFree;
        public float MinimumIntervalSeconds => minimumIntervalSeconds;
        public int MaxShowsPerSession => maxShowsPerSession;

        internal AdvertisingPlacementDefinition CreateDefinition()
        {
            Validate();

            return new AdvertisingPlacementDefinition(
                id,
                format,
                androidAdUnitId,
                appleAdUnitId,
                enabled,
                autoPreload,
                suppressWhenAdFree,
                TimeSpan.FromSeconds(minimumIntervalSeconds),
                maxShowsPerSession);
        }

        internal void Validate()
        {
            AdvertisingPlacementId.Require(id, nameof(id));

            if (!Enum.IsDefined(typeof(AdvertisingFormat), format))
            {
                throw new InvalidOperationException(
                    $"Advertising placement '{id}' has an unsupported format.");
            }

            if (float.IsNaN(minimumIntervalSeconds) ||
                float.IsInfinity(minimumIntervalSeconds) ||
                minimumIntervalSeconds < 0f)
            {
                throw new InvalidOperationException(
                    $"Advertising placement '{id}' minimum interval must be finite and non-negative.");
            }

            if (maxShowsPerSession < 0)
            {
                throw new InvalidOperationException(
                    $"Advertising placement '{id}' session limit cannot be negative.");
            }

            if (enabled &&
                string.IsNullOrWhiteSpace(androidAdUnitId) &&
                string.IsNullOrWhiteSpace(appleAdUnitId))
            {
                throw new InvalidOperationException(
                    $"Enabled advertising placement '{id}' requires an Android or Apple ad unit id.");
            }
        }
    }

    [CreateAssetMenu(
        fileName = "AdvertisingCatalog",
        menuName = "Unity Architect/Advertising/Catalog")]
    public sealed class AdvertisingCatalog :
        ScriptableObject,
        IAdvertisingCatalog
    {
        [SerializeField]
        private AdvertisingPlacementEntry[] entries =
            Array.Empty<AdvertisingPlacementEntry>();

        private IReadOnlyList<AdvertisingPlacementDefinition>
            _cachedPlacements;

        public IReadOnlyList<AdvertisingPlacementEntry> Entries =>
            entries ?? Array.Empty<AdvertisingPlacementEntry>();

        IReadOnlyList<AdvertisingPlacementDefinition>
            IAdvertisingCatalog.Placements => GetPlacements();

        public IReadOnlyList<AdvertisingPlacementDefinition> GetPlacements()
        {
            Validate();

            if (_cachedPlacements != null)
            {
                return _cachedPlacements;
            }

            var placements =
                new AdvertisingPlacementDefinition[entries.Length];

            for (int index = 0; index < entries.Length; index++)
            {
                placements[index] = entries[index].CreateDefinition();
            }

            _cachedPlacements = Array.AsReadOnly(placements);
            return _cachedPlacements;
        }

        public bool Contains(string placementId)
        {
            if (string.IsNullOrWhiteSpace(placementId) || entries == null)
            {
                return false;
            }

            string normalized = placementId.Trim();

            for (int index = 0; index < entries.Length; index++)
            {
                AdvertisingPlacementEntry entry = entries[index];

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
                    $"Advertising catalog '{name}' requires at least one placement.");
            }

            var ids = new HashSet<string>(StringComparer.Ordinal);
            var androidIds = new HashSet<string>(StringComparer.Ordinal);
            var appleIds = new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < entries.Length; index++)
            {
                AdvertisingPlacementEntry entry = entries[index]
                    ?? throw new InvalidOperationException(
                        $"Advertising catalog '{name}' entry at index {index} is missing.");

                entry.Validate();

                if (!ids.Add(entry.Id))
                {
                    throw new InvalidOperationException(
                        $"Advertising catalog '{name}' contains duplicate placement id '{entry.Id}'.");
                }

                AddUniqueAdUnitId(
                    androidIds,
                    entry.AndroidAdUnitId,
                    "Android",
                    entry.Id);
                AddUniqueAdUnitId(
                    appleIds,
                    entry.AppleAdUnitId,
                    "Apple",
                    entry.Id);
            }
        }

        private void OnValidate()
        {
            _cachedPlacements = null;
        }

        private static void AddUniqueAdUnitId(
            HashSet<string> ids,
            string value,
            string platform,
            string placementId)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            string normalized = value.Trim();

            if (!ids.Add(normalized))
            {
                throw new InvalidOperationException(
                    $"Advertising placement '{placementId}' reuses {platform} ad unit id '{normalized}'.");
            }
        }
    }
}
