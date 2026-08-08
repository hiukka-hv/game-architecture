using System;
using UnityEngine;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    public abstract class AdvertisingPlacementAsset : ScriptableObject
    {
        [SerializeField]
        private string id;

        [SerializeField]
        private UnityAdvertisingProviderFactoryAsset provider;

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
            "When enabled, an access-policy package may suppress this " +
            "placement. Rewarded placements normally leave this disabled.")]
        [SerializeField]
        private bool removable = true;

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
        public bool IsRemovable => removable;
        public float MinimumIntervalSeconds => minimumIntervalSeconds;
        public int MaxShowsPerSession => maxShowsPerSession;

        public UnityAdvertisingProviderFactoryAsset ProviderFactory =>
            provider;

        public AdvertisingPlacementDefinition CreateDefinition()
        {
            Validate();

            return new AdvertisingPlacementDefinition(
                id,
                format,
                androidAdUnitId,
                appleAdUnitId,
                enabled,
                autoPreload,
                removable,
                TimeSpan.FromSeconds(minimumIntervalSeconds),
                maxShowsPerSession);
        }

        public void Validate()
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

            UnityAdvertisingProviderFactoryAsset provider = ProviderFactory;

            if (provider == null)
            {
                throw new InvalidOperationException(
                    $"Advertising placement '{id}' requires a provider asset.");
            }

            Type placementType = provider.PlacementAssetType;

            if (placementType == null ||
                !typeof(AdvertisingPlacementAsset).IsAssignableFrom(
                    placementType) ||
                !placementType.IsInstanceOfType(this))
            {
                throw new InvalidOperationException(
                    $"Advertising provider '{provider.name}' does not support placement asset type '{GetType().Name}'.");
            }

            ValidateProviderConfiguration();
        }

        protected abstract void ValidateProviderConfiguration();
    }
}
