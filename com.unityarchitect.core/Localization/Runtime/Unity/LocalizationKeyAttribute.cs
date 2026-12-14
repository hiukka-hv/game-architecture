using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Localization
{
    /// <summary>
    /// Draws a serialized localization-key string through the project
    /// LocalizationConfig instead of as an unrestricted text field.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class LocalizationKeyAttribute : PropertyAttribute
    {
    }
}
