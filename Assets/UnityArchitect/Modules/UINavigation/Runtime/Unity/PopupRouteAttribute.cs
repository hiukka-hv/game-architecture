using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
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
