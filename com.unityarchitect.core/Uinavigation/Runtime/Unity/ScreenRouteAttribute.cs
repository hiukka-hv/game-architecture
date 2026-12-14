using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    /// <summary>
    /// Selects a screen route registered by a loaded UI Navigation Installer.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class ScreenRouteAttribute : PropertyAttribute
    {
    }
}
