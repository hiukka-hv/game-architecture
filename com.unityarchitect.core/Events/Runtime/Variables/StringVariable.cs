using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Events
{
    [CreateAssetMenu(
        fileName = "StringVariable",
        menuName = "Unity Architect/Variables/String Variable")]
    public sealed class StringVariable : ScriptableVariable<string>
    {
    }
}
