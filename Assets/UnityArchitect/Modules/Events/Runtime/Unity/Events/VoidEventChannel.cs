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
        private ScriptableSignal<byte> _signal;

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
            Action handler,
            int priority = 0,
            Object owner = null,
            string description = null)
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            EnsureRuntimeSession();
            return _signal.Subscribe(
                _ => handler(),
                priority,
                owner,
                description,
                handler);
        }

        public void Raise()
        {
            EnsureRuntimeSession();
            _signal.Raise(0);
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
            _signal = new ScriptableSignal<byte>();
            _runtimeGeneration = generation;
        }
    }
}
