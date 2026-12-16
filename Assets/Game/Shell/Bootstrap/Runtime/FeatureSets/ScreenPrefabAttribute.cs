using System;
using UnityEngine;

namespace Game.Bootstrap
{
    /// <summary>
    /// Marks the prefab field of a config that names the screen a package scene mounts (application UI, splash, menu,
    /// gameplay). <c>Customize Screen For Game</c> finds such configs and gives the game its own variant of the screen.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class ScreenPrefabAttribute : PropertyAttribute
    {
    }
}
