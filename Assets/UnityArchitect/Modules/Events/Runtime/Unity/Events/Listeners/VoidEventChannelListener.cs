using UnityEngine;
using UnityEngine.Events;

namespace UnityArchitect.Platforms.Unity.Events
{
    [AddComponentMenu(
        "Unity Architect/Events/Void Event Channel Listener")]
    public sealed class VoidEventChannelListener :
        ScriptableEventChannelListener
    {
        [SerializeField]
        private VoidEventChannel channel = null;

        [SerializeField]
        private int priority = 0;

        [SerializeField]
        private UnityEvent response = new UnityEvent();

        private void OnEnable()
        {
            Bind(channel, response.Invoke, priority);
        }
    }
}
