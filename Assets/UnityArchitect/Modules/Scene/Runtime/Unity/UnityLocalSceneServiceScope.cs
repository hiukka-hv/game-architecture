using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Scene
{
    /// <summary>
    /// Scene service scope whose services live only while its scene is loaded.
    /// </summary>
    [AddComponentMenu("Unity Architect/Scene Services/Local Scope")]
    public sealed class UnityLocalSceneServiceScope :
        UnitySceneServiceScope
    {
        internal override bool IsShared => false;
    }
}
