using System;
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

    public abstract class ScriptableEventChannel<T> :
        ScriptableEventChannelBase
    {
        [NonSerialized]
        private ScriptableSignal<T> _signal;

        [NonSerialized]
        private int _runtimeGeneration = int.MinValue;

        public override int SubscriberCount
        {
            get
            {
                EnsureRuntimeSession();
                return _signal.SubscriberCount;
            }
        }

        public override int SubscriptionVersion
        {
            get
            {
                EnsureRuntimeSession();
                return unchecked(
                    (_runtimeGeneration * 397) ^ _signal.Version);
            }
        }

        public IScriptableSubscription Subscribe(
            Action<T> handler,
            int priority = 0,
            Object owner = null,
            string description = null)
        {
            EnsureRuntimeSession();
            return _signal.Subscribe(
                handler,
                priority,
                owner,
                description);
        }

        public void Raise(T value)
        {
            EnsureRuntimeSession();
            _signal.Raise(value);
        }

        public override ScriptableSubscriberInfo[]
            GetSubscriberSnapshot()
        {
            EnsureRuntimeSession();
            return _signal.GetSubscriberSnapshot();
        }

        private void EnsureRuntimeSession()
        {
            int generation = ScriptableRuntimeSession.Generation;
            if (_signal != null && _runtimeGeneration == generation)
            {
                return;
            }

            _signal?.Clear();
            _signal = new ScriptableSignal<T>();
            _runtimeGeneration = generation;
        }
    }
}
