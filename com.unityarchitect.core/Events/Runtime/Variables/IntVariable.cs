using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Events
{
    [CreateAssetMenu(
        fileName = "IntVariable",
        menuName = "Unity Architect/Variables/Int Variable")]
    public sealed class IntVariable : ScriptableVariable<int>
    {
    }
}
