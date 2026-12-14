using UnityEngine;
using Object = UnityEngine.Object;

namespace UnityArchitect.Platforms.Unity.Events
{
    public abstract class ScriptableEventChannelBase : ScriptableObject
    {
        [SerializeField]
        [TextArea]
        private string description = string.Empty;

        public string Description => description;
        public abstract int SubscriberCount { get; }
        public abstract int SubscriptionVersion { get; }

        public abstract ScriptableSubscriberInfo[]
            GetSubscriberSnapshot();
    }
}
