using UnityEngine;

namespace Game.Tracking
{
    /// <summary>
    /// Marks a string field that holds a tracking placement; the Inspector offers the placements of that
    /// <see cref="TrackingPlacementKind"/> listed in the <see cref="TrackingConfig"/> the project runs with.
    /// </summary>
    public sealed class TrackingPlacementAttribute : PropertyAttribute
    {
        public TrackingPlacementAttribute(TrackingPlacementKind kind) => Kind = kind;

        public TrackingPlacementKind Kind { get; }
    }
}
