using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Inspector
{
    /// <summary>Lets a referenced ScriptableObject be edited where it is referenced.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class ExpandableAttribute : PropertyAttribute
    {
    }
}
