using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    public enum AdvertisingSimulationAnchor
    {
        TopLeft = 0,
        TopCenter = 1,
        TopRight = 2,
        Center = 3,
        CenterLeft = 4,
        CenterRight = 5,
        BottomLeft = 6,
        BottomCenter = 7,
        BottomRight = 8
    }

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

            if (!Enum.IsDefined(
                    typeof(AdvertisingSimulationAnchor),
                    anchor))
            {
                throw new ArgumentOutOfRangeException(nameof(anchor));
            }

            ReferenceSize = referenceSize;
            Anchor = anchor;
            AdaptiveWidth = adaptiveWidth;
            BackgroundColor = backgroundColor;
        }

        public static AdvertisingSimulationViewOptions DefaultFor(
            string formatKey)
        {
            string normalized = AdvertisingFormatDescriptor.RequireKey(
                formatKey,
                nameof(formatKey));

            if (string.Equals(
                    normalized,
                    "mrec",
                    StringComparison.Ordinal))
            {
                return new AdvertisingSimulationViewOptions(
                    new Vector2(300f, 250f),
                    AdvertisingSimulationAnchor.Center,
                    false,
                    new Color(0.12f, 0.18f, 0.28f, 1f));
            }

            if (string.Equals(
                    normalized,
                    "native",
                    StringComparison.Ordinal))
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
                string.Equals(
                    normalized,
                    "banner",
                    StringComparison.Ordinal),
                new Color(0.12f, 0.18f, 0.28f, 1f));
        }
    }

    public interface IAdvertisingSimulationViewOptionsProvider
    {
        AdvertisingSimulationViewOptions CreateSimulationViewOptions();
    }

    public enum AdvertisingSimulationShowOutcome
    {
        Completed = 0,
        RewardEarned = 1,
        Failed = 2
    }

    public interface IAdvertisingSimulationPresentation : IDisposable
    {
        event Action<string> Clicked;

        void Initialize(
            IReadOnlyList<AdvertisingPlacementDefinition> placements);

        Task SetDisplayVisibleAsync(
            string placementId,
            bool visible,
            CancellationToken cancellationToken = default);

        Task UpdateNativeOverlayAsync(
            AdvertisingNativeOverlayRequest request,
            CancellationToken cancellationToken = default);

        Task DestroyDisplayAsync(
            string placementId,
            CancellationToken cancellationToken = default);

        Task<AdvertisingSimulationShowOutcome> ShowAsync(
            AdvertisingShowRequest request,
            CancellationToken cancellationToken = default);
    }

    public static class AdvertisingEditorSimulationBridge
    {
        private static readonly object Sync = new object();
        private static Func<IReadOnlyList<AdvertisingPlacementAsset>,
            IAdvertisingSimulationPresentation> _factory;

        public static void RegisterFactory(
            Func<IReadOnlyList<AdvertisingPlacementAsset>,
                IAdvertisingSimulationPresentation> factory)
        {
            lock (Sync)
            {
                _factory = factory
                    ?? throw new ArgumentNullException(nameof(factory));
            }
        }

        internal static bool TryCreateGateway(
            IReadOnlyList<AdvertisingPlacementAsset> placements,
            out IAdvertisingGateway gateway)
        {
            Func<IReadOnlyList<AdvertisingPlacementAsset>,
                IAdvertisingSimulationPresentation> factory;

            lock (Sync)
            {
                factory = _factory;
            }

            if (factory == null)
            {
                gateway = null;
                return false;
            }

            IAdvertisingSimulationPresentation presentation =
                factory(placements)
                ?? throw new InvalidOperationException(
                    "Advertising Editor simulation factory returned no presentation.");
            gateway = new SimulationAdvertisingGateway(presentation);
            return true;
        }
    }
}
