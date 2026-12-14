using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Input
{
    /// <summary>Marks a string field as an input action id chosen from the map named by another field.</summary>
    public sealed class InputActionIdAttribute : PropertyAttribute
    {
        public string MapPropertyName { get; }

        public InputActionIdAttribute(string mapPropertyName)
        {
            MapPropertyName = string.IsNullOrWhiteSpace(mapPropertyName)
                ? throw new ArgumentException(
                    "Map property name cannot be empty.",
                    nameof(mapPropertyName))
                : mapPropertyName;
        }
    }
}
