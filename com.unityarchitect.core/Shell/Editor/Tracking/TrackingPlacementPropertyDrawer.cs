using System;
using Game.Tracking;
using UnityEditor;

namespace Game.Editor
{
    /// <summary>Picks a placement of the field's kind from the Tracking config the project runs with.</summary>
    [CustomPropertyDrawer(typeof(TrackingPlacementAttribute))]
    internal sealed class TrackingPlacementPropertyDrawer : IdListPropertyDrawer
    {
        protected override string SourceName => "Tracking Config";

        protected override string[] GetIds(SerializedProperty property)
        {
            TrackingConfig config = GameConfigsInUse.Find<TrackingConfig>();
            TrackingPlacementKind kind = ((TrackingPlacementAttribute)attribute).Kind;
            return config == null ? Array.Empty<string>() : config.PlacementsOf(kind);
        }
    }
}
