using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Input
{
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
