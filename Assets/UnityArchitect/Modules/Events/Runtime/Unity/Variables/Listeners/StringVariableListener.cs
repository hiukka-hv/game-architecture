using UnityEngine;
using UnityEngine.Events;

namespace UnityArchitect.Platforms.Unity.Events
{
    [AddComponentMenu(
        "Unity Architect/Variables/String Variable Listener")]
    public sealed class StringVariableListener : ScriptableVariableListener
    {
        [SerializeField]
        private StringVariable variable = null;

        [SerializeField]
        private bool invokeCurrentValueOnEnable = true;

        [SerializeField]
        private int priority = 0;

        [SerializeField]
        private UnityEvent<string> response = new UnityEvent<string>();

        private void OnEnable()
        {
            Bind(
                variable,
                response.Invoke,
                invokeCurrentValueOnEnable,
                priority);
        }
    }
}
