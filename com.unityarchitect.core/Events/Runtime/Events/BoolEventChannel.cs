using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Events
{
    [CreateAssetMenu(
        fileName = "BoolEventChannel",
        menuName = "Unity Architect/Events/Bool Event Channel")]
    public sealed class BoolEventChannel : ScriptableEventChannel<bool>
    {
    }
}
