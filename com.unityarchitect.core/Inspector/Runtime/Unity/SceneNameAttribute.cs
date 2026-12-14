using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Inspector
{
    /// <summary>Picks a string field from the scenes listed in Build Settings.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SceneNameAttribute : PropertyAttribute
    {
    }
}
