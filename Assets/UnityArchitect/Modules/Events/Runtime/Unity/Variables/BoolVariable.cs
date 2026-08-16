using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Events
{
    [CreateAssetMenu(
        fileName = "BoolVariable",
        menuName = "Unity Architect/Variables/Bool Variable")]
    public sealed class BoolVariable : ScriptableVariable<bool>
    {
    }
}
