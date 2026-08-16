using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Events
{
    [CreateAssetMenu(
        fileName = "StringEventChannel",
        menuName = "Unity Architect/Events/String Event Channel")]
    public sealed class StringEventChannel : ScriptableEventChannel<string>
    {
    }
}
