using UnityEngine;
using UnityEngine.Events;

namespace UnityArchitect.Platforms.Unity.Events
{
    [AddComponentMenu(
        "Unity Architect/Events/Float Event Channel Listener")]
    public sealed class FloatEventChannelListener :
        ScriptableEventChannelListener
    {
        [SerializeField]
        private FloatEventChannel channel = null;

        [SerializeField]
        private int priority = 0;

        [SerializeField]
        private UnityEvent<float> response = new UnityEvent<float>();

        private void OnEnable()
        {
            Bind(channel, response.Invoke, priority);
        }
    }
}
