using UnityEngine;
using UnityEngine.Events;

namespace UnityArchitect.Platforms.Unity.Events
{
    [AddComponentMenu(
        "Unity Architect/Variables/Bool Variable Listener")]
    public sealed class BoolVariableListener : ScriptableVariableListener
    {
        [SerializeField]
        private BoolVariable variable = null;

        [SerializeField]
        private bool invokeCurrentValueOnEnable = true;

        [SerializeField]
        private int priority = 0;

        [SerializeField]
        private UnityEvent<bool> response = new UnityEvent<bool>();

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
