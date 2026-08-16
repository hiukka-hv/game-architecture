using UnityEngine;
using UnityEngine.Events;

namespace UnityArchitect.Platforms.Unity.Events
{
    [AddComponentMenu(
        "Unity Architect/Variables/Float Variable Listener")]
    public sealed class FloatVariableListener : ScriptableVariableListener
    {
        [SerializeField]
        private FloatVariable variable = null;

        [SerializeField]
        private bool invokeCurrentValueOnEnable = true;

        [SerializeField]
        private int priority = 0;

        [SerializeField]
        private UnityEvent<float> response = new UnityEvent<float>();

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
