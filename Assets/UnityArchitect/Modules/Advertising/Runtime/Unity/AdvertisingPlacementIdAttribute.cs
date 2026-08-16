using UnityEngine;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    public sealed class AdvertisingPlacementIdAttribute : PropertyAttribute
    {
        public bool HasBehaviorFilter { get; }
        public AdvertisingBehavior Behavior { get; }
        public bool HasFormatFilter { get; }
        public string FormatKey { get; }

        public AdvertisingPlacementIdAttribute()
        {
        }

        public AdvertisingPlacementIdAttribute(
            AdvertisingBehavior behavior)
        {
            HasBehaviorFilter = true;
            Behavior = behavior;
        }

        public AdvertisingPlacementIdAttribute(
            AdvertisingBehavior behavior,
            string formatKey)
        {
            HasBehaviorFilter = true;
            Behavior = behavior;
            HasFormatFilter = !string.IsNullOrWhiteSpace(formatKey);
            FormatKey = HasFormatFilter
                ? AdvertisingFormatDescriptor.RequireKey(formatKey)
                : string.Empty;
        }
    }
}
