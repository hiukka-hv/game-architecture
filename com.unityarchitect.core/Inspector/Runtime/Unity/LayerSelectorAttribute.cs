using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Inspector
{
    /// <summary>Picks an int field from the project layers.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class LayerSelectorAttribute : PropertyAttribute
    {
    }
}
