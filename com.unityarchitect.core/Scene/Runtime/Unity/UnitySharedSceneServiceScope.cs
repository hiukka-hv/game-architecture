using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Scene
{
    /// <summary>
    /// Scene service scope that publishes its services to other scenes.
    /// </summary>
    [AddComponentMenu("Unity Architect/Scene Services/Shared Scope")]
    public sealed class UnitySharedSceneServiceScope :
        UnitySceneServiceScope
    {
        internal override bool IsShared => true;
    }
}
