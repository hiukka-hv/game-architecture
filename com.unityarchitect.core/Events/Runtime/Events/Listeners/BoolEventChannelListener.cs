using UnityEngine;
using UnityEngine.Events;

namespace UnityArchitect.Platforms.Unity.Events
{
    [AddComponentMenu(
        "Unity Architect/Events/Bool Event Channel Listener")]
    public sealed class BoolEventChannelListener :
        ScriptableEventChannelListener
    {
        [SerializeField]
        private BoolEventChannel channel = null;

        [SerializeField]
        private int priority = 0;

        [SerializeField]
        private UnityEvent<bool> response = new UnityEvent<bool>();

        private void OnEnable()
        {
            Bind(channel, response.Invoke, priority);
        }
    }
}
