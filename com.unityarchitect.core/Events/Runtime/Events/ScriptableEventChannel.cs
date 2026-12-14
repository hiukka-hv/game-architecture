using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnityArchitect.Platforms.Unity.Events
{
    public abstract class ScriptableEventChannel<T> :
        ScriptableEventChannelBase
    {
        [NonSerialized]
        private ScriptableSignalSession<T> _session;

        private ScriptableSignalSession<T> Session =>
            _session ??= new ScriptableSignalSession<T>();

        public override int SubscriberCount =>
            Session.Signal.SubscriberCount;

        public override int SubscriptionVersion =>
            Session.GetSubscriptionVersion();

        public IScriptableSubscription Subscribe(
            Action<T> handler,
            int priority = 0,
            Object owner = null,
            string description = null)
        {
            return Session.Signal.Subscribe(handler, priority, owner, description);
        }

        public void Raise(T value)
        {
            Session.Signal.Raise(value);
        }

        public override ScriptableSubscriberInfo[]
            GetSubscriberSnapshot()
        {
            return Session.Signal.GetSubscriberSnapshot();
        }
    }
}
