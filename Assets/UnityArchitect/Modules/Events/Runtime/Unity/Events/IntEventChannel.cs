using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Events
{
    [CreateAssetMenu(
        fileName = "IntEventChannel",
        menuName = "Unity Architect/Events/Int Event Channel")]
    public sealed class IntEventChannel : ScriptableEventChannel<int>
    {
    }
}
