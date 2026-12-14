using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Inspector
{
    /// <summary>Picks a string field from the project tags.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class TagSelectorAttribute : PropertyAttribute
    {
    }
}
