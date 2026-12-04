using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Inspector
{
    /// <summary>Shows the value in the Inspector without letting it be edited.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class ReadOnlyFieldAttribute : PropertyAttribute
    {
    }
}
