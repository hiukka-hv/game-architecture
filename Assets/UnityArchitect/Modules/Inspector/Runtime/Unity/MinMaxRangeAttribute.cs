using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Inspector
{
    /// <summary>Edits a Vector2 or Vector2Int as a minimum and maximum inside fixed limits.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class MinMaxRangeAttribute : PropertyAttribute
    {
        public MinMaxRangeAttribute(float minimum, float maximum)
        {
            if (maximum <= minimum)
            {
                throw new ArgumentOutOfRangeException(nameof(maximum), "The maximum must exceed the minimum.");
            }

            Minimum = minimum;
            Maximum = maximum;
        }

        public float Minimum { get; }
        public float Maximum { get; }
    }
}
