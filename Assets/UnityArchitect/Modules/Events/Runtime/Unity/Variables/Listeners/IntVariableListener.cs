using UnityEngine;
using UnityEngine.Events;

namespace UnityArchitect.Platforms.Unity.Events
{
    [AddComponentMenu(
        "Unity Architect/Variables/Int Variable Listener")]
    public sealed class IntVariableListener : ScriptableVariableListener
    {
        [SerializeField]
        private IntVariable variable = null;

        [SerializeField]
        private bool invokeCurrentValueOnEnable = true;

        [SerializeField]
        private int priority = 0;

        [SerializeField]
        private UnityEvent<int> response = new UnityEvent<int>();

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
