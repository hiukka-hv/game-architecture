using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class PopupIdAttribute : PropertyAttribute
    {
        public Type RequiredTargetType { get; }

        public PopupIdAttribute()
        {
        }

        public PopupIdAttribute(Type requiredTargetType)
        {
            RequiredTargetType = requiredTargetType;
        }
    }
}
