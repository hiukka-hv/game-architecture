using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Scene
{
    [AddComponentMenu("Unity Architect/Scene Services/Shared Scope")]
    public sealed class UnitySharedSceneServiceScope :
        UnitySceneServiceScope
    {
        internal override bool IsShared => true;
    }
}
