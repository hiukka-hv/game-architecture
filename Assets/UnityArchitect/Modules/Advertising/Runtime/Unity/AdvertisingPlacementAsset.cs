using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    public class AdvertisingPlacementAsset : ScriptableObject
    {
        [FormerlySerializedAs("id")]
        [SerializeField]
        private string placementKey;

        [SerializeField]
        private string formatKey = "interstitial";

        [SerializeField]
        private AdvertisingBehavior behavior =
            AdvertisingBehavior.Fullscreen;

        [SerializeField]
        private bool autoPreload = true;

        [Min(0f)]
        [SerializeField]
        private float minimumIntervalSeconds;

        [Min(0)]
        [SerializeField]
        private int maxShowsPerSession;

        [SerializeField]
        private List<UnityAdvertisingShowCondition> showConditions =
            new List<UnityAdvertisingShowCondition>();

        public string PlacementKey => placementKey;
        public string Id => placementKey;
        public virtual string FormatKey => formatKey;
        public virtual AdvertisingBehavior Behavior => behavior;
        public AdvertisingFormat Format =>
            CreateDefinition().Format;
        public bool AutoPreload => autoPreload;
        public float MinimumIntervalSeconds => minimumIntervalSeconds;
        public int MaxShowsPerSession => maxShowsPerSession;
        public IReadOnlyList<UnityAdvertisingShowCondition> ShowConditions =>
            showConditions != null
                ? showConditions
                : Array.Empty<UnityAdvertisingShowCondition>();

        public AdvertisingPlacementDefinition CreateDefinition()
        {
            Validate();

            return new AdvertisingPlacementDefinition(
                placementKey,
                FormatKey,
                Behavior,
                autoPreload,
                TimeSpan.FromSeconds(minimumIntervalSeconds),
                maxShowsPerSession);
        }

        public virtual void Validate()
        {
            AdvertisingPlacementId.Require(
                placementKey,
                nameof(placementKey));
            AdvertisingFormatDescriptor.RequireKey(
                FormatKey,
                nameof(formatKey));

            if (!Enum.IsDefined(typeof(AdvertisingBehavior), Behavior))
            {
                throw new InvalidOperationException(
                    $"Advertising placement '{placementKey}' has an unsupported behavior.");
            }

            if (float.IsNaN(minimumIntervalSeconds) ||
                float.IsInfinity(minimumIntervalSeconds) ||
                minimumIntervalSeconds < 0f)
            {
                throw new InvalidOperationException(
                    $"Advertising placement '{placementKey}' minimum interval must be finite and non-negative.");
            }

            if (maxShowsPerSession < 0)
            {
                throw new InvalidOperationException(
                    $"Advertising placement '{placementKey}' session limit cannot be negative.");
            }

            var uniqueConditions =
                new HashSet<UnityAdvertisingShowCondition>();

            for (int index = 0; index < ShowConditions.Count; index++)
            {
                UnityAdvertisingShowCondition condition = ShowConditions[index];

                if (condition == null)
                {
                    throw new InvalidOperationException(
                        $"Advertising placement '{placementKey}' show condition at index {index} is missing. Remove it or restore its condition type.");
                }

                if (!uniqueConditions.Add(condition))
                {
                    throw new InvalidOperationException(
                        $"Advertising placement '{placementKey}' references show condition asset '{condition.name}' more than once.");
                }

                try
                {
                    condition.Validate(this);
                }
                catch (Exception exception)
                {
                    throw new InvalidOperationException(
                        $"Advertising placement '{placementKey}' show condition '{condition.DisplayName}' is invalid: {exception.Message}",
                        exception);
                }
            }
        }
    }
}
