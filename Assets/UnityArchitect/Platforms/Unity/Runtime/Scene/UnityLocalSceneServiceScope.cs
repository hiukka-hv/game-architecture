using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Scene
{
    [AddComponentMenu("Unity Architect/Scene Services/Local Scope")]
    public sealed class UnityLocalSceneServiceScope :
        UnitySceneServiceScope
    {
        internal override bool IsShared => false;
    }
}
