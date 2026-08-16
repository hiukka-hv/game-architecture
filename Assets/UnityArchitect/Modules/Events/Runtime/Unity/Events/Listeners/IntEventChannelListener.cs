using UnityEngine;
using UnityEngine.Events;

namespace UnityArchitect.Platforms.Unity.Events
{
    [AddComponentMenu(
        "Unity Architect/Events/Int Event Channel Listener")]
    public sealed class IntEventChannelListener :
        ScriptableEventChannelListener
    {
        [SerializeField]
        private IntEventChannel channel = null;

        [SerializeField]
        private int priority = 0;

        [SerializeField]
        private UnityEvent<int> response = new UnityEvent<int>();

        private void OnEnable()
        {
            Bind(channel, response.Invoke, priority);
        }
    }
}
