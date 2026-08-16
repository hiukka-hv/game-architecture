using UnityEngine;
using UnityEngine.Events;

namespace UnityArchitect.Platforms.Unity.Events
{
    [AddComponentMenu(
        "Unity Architect/Events/String Event Channel Listener")]
    public sealed class StringEventChannelListener :
        ScriptableEventChannelListener
    {
        [SerializeField]
        private StringEventChannel channel = null;

        [SerializeField]
        private int priority = 0;

        [SerializeField]
        private UnityEvent<string> response = new UnityEvent<string>();

        private void OnEnable()
        {
            Bind(channel, response.Invoke, priority);
        }
    }
}
