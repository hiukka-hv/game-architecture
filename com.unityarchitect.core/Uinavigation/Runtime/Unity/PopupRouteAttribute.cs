using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    /// <summary>
    /// Marks a string field that must hold a popup route; the editor shows a picker.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class PopupRouteAttribute : PropertyAttribute
    {
        public Type RequiredTargetType { get; }

        public PopupRouteAttribute()
        {
        }

        public PopupRouteAttribute(Type requiredTargetType)
        {
            RequiredTargetType = requiredTargetType;
        }
    }
}
