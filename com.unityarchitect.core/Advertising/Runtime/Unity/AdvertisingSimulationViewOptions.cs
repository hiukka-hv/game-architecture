using System;
using UnityEngine;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    public sealed class AdvertisingSimulationViewOptions
    {
        public Vector2 ReferenceSize { get; }
        public AdvertisingSimulationAnchor Anchor { get; }
        public bool AdaptiveWidth { get; }
        public Color BackgroundColor { get; }

        public AdvertisingSimulationViewOptions(
            Vector2 referenceSize,
            AdvertisingSimulationAnchor anchor,
            bool adaptiveWidth,
            Color backgroundColor)
        {
            if (referenceSize.x <= 0f ||
                referenceSize.y <= 0f ||
                float.IsNaN(referenceSize.x) ||
                float.IsNaN(referenceSize.y) ||
                float.IsInfinity(referenceSize.x) ||
                float.IsInfinity(referenceSize.y))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(referenceSize),
                    "Simulation view size must be finite and positive.");
            }

            if (!Enum.IsDefined(typeof(AdvertisingSimulationAnchor), anchor))
            {
                throw new ArgumentOutOfRangeException(nameof(anchor));
            }

            ReferenceSize = referenceSize;
            Anchor = anchor;
            AdaptiveWidth = adaptiveWidth;
            BackgroundColor = backgroundColor;
        }

        public static AdvertisingSimulationViewOptions DefaultFor(string formatKey)
        {
            string normalized = AdvertisingFormatDescriptor.RequireKey(formatKey, nameof(formatKey));

            if (string.Equals(normalized, "mrec", StringComparison.Ordinal))
            {
                return new AdvertisingSimulationViewOptions(
                    new Vector2(300f, 250f),
                    AdvertisingSimulationAnchor.Center,
                    false,
                    new Color(0.12f, 0.18f, 0.28f, 1f));
            }

            if (string.Equals(normalized, "native", StringComparison.Ordinal))
            {
                return new AdvertisingSimulationViewOptions(
                    new Vector2(360f, 120f),
                    AdvertisingSimulationAnchor.BottomCenter,
                    false,
                    new Color(0.12f, 0.18f, 0.28f, 1f));
            }

            return new AdvertisingSimulationViewOptions(
                new Vector2(320f, 50f),
                AdvertisingSimulationAnchor.BottomCenter,
                string.Equals(normalized, "banner", StringComparison.Ordinal),
                new Color(0.12f, 0.18f, 0.28f, 1f));
        }
    }
}
