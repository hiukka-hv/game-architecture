using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Events
{
    [CreateAssetMenu(
        fileName = "FloatEventChannel",
        menuName = "Unity Architect/Events/Float Event Channel")]
    public sealed class FloatEventChannel : ScriptableEventChannel<float>
    {
    }
}
