using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnityArchitect.Platforms.Unity.Events
{
    [CreateAssetMenu(
        fileName = "VoidEventChannel",
        menuName = "Unity Architect/Events/Void Event Channel")]
    public sealed class VoidEventChannel : ScriptableEventChannelBase
    {
        [NonSerialized]
        private ScriptableSignalSession<byte> _session;

        private ScriptableSignalSession<byte> Session =>
            _session ??= new ScriptableSignalSession<byte>();

        public override int SubscriberCount =>
            Session.Signal.SubscriberCount;

        public override int SubscriptionVersion =>
            Session.GetSubscriptionVersion();

        public IScriptableSubscription Subscribe(
            Action handler,
            int priority = 0,
            Object owner = null,
            string description = null)
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            return Session.Signal.Subscribe(_ => handler(), priority, owner, description, handler);
        }

        public void Raise()
        {
            Session.Signal.Raise(0);
        }

        public override ScriptableSubscriberInfo[]
            GetSubscriberSnapshot()
        {
            return Session.Signal.GetSubscriberSnapshot();
        }
    }
}
