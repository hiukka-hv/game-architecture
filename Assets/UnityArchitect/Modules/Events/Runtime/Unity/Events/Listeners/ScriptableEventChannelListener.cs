using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Events
{
    public abstract class ScriptableEventChannelListener : MonoBehaviour
    {
        private IScriptableSubscription _subscription;

        protected void Bind(
            VoidEventChannel channel,
            Action handler,
            int priority = 0)
        {
            ReleaseSubscription();

            if (!Application.isPlaying)
            {
                return;
            }

            if (channel == null)
            {
                Debug.LogError(
                    $"{GetType().Name} requires a Void Event Channel.",
                    this);
                return;
            }

            _subscription = channel.Subscribe(
                handler,
                priority,
                this,
                GetType().Name);
        }

        protected void Bind<T>(
            ScriptableEventChannel<T> channel,
            Action<T> handler,
            int priority = 0)
        {
            ReleaseSubscription();

            if (!Application.isPlaying)
            {
                return;
            }

            if (channel == null)
            {
                Debug.LogError(
                    $"{GetType().Name} requires an Event Channel.",
                    this);
                return;
            }

            _subscription = channel.Subscribe(
                handler,
                priority,
                this,
                GetType().Name);
        }

        protected virtual void OnDisable()
        {
            ReleaseSubscription();
        }

        private void ReleaseSubscription()
        {
            _subscription?.Dispose();
            _subscription = null;
        }
    }
}
