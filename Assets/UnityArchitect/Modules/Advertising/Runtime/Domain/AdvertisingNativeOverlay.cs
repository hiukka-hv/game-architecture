using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Advertising
{
    /// <summary>
    /// Provider-neutral screen-space rectangle for a native advertising view.
    /// Coordinates use a bottom-left origin and normalized viewport units.
    /// </summary>
    public readonly struct AdvertisingNativeOverlayRect :
        IEquatable<AdvertisingNativeOverlayRect>
    {
        public float X { get; }
        public float Y { get; }
        public float Width { get; }
        public float Height { get; }

        public AdvertisingNativeOverlayRect(
            float x,
            float y,
            float width,
            float height)
        {
            RequireFinite(x, nameof(x));
            RequireFinite(y, nameof(y));
            RequireFinite(width, nameof(width));
            RequireFinite(height, nameof(height));

            if (width <= 0f || height <= 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(width),
                    "Native overlay width and height must be positive.");
            }

            if (x < 0f || y < 0f ||
                x + width > 1.0001f ||
                y + height > 1.0001f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(x),
                    "Native overlay rectangle must stay inside the normalized viewport.");
            }

            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public bool Equals(AdvertisingNativeOverlayRect other)
        {
            return X.Equals(other.X) &&
                   Y.Equals(other.Y) &&
                   Width.Equals(other.Width) &&
                   Height.Equals(other.Height);
        }

        public override bool Equals(object obj)
        {
            return obj is AdvertisingNativeOverlayRect other &&
                   Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = X.GetHashCode();
                hash = (hash * 397) ^ Y.GetHashCode();
                hash = (hash * 397) ^ Width.GetHashCode();
                hash = (hash * 397) ^ Height.GetHashCode();
                return hash;
            }
        }

        public static bool operator ==(
            AdvertisingNativeOverlayRect left,
            AdvertisingNativeOverlayRect right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(
            AdvertisingNativeOverlayRect left,
            AdvertisingNativeOverlayRect right)
        {
            return !left.Equals(right);
        }

        private static void RequireFinite(float value, string parameterName)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(
                    parameterName,
                    "Native overlay coordinates must be finite.");
            }
        }
    }

    public sealed class AdvertisingNativeOverlayRequest
    {
        public string PlacementId { get; }
        public AdvertisingNativeOverlayRect ViewportRect { get; }

        public AdvertisingNativeOverlayRequest(
            string placementId,
            AdvertisingNativeOverlayRect viewportRect)
        {
            if (viewportRect.Width <= 0f || viewportRect.Height <= 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(viewportRect),
                    "Native overlay request requires a valid viewport rectangle.");
            }

            PlacementId = AdvertisingPlacementId.Require(placementId);
            ViewportRect = viewportRect;
        }
    }

    /// <summary>
    /// Optional provider capability for positioning a platform-native ad view.
    /// Visibility and destruction remain owned by IAdvertisingGateway.
    /// </summary>
    public interface IAdvertisingNativeOverlayGateway
    {
        Task<AdvertisingOperationResult> UpdateNativeOverlayAsync(
            AdvertisingNativeOverlayRequest request,
            CancellationToken cancellationToken = default);
    }
}
