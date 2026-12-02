using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Events
{
    public abstract class ScriptableEventChannelListener : MonoBehaviour
    {
        private IScriptableSubscription _subscription;

        protected void Bind(VoidEventChannel channel, Action handler, int priority = 0)
        {
            if (!CanBind(channel, "a Void Event Channel"))
            {
                return;
            }

            _subscription = channel.Subscribe(handler, priority, this, GetType().Name);
        }

        protected void Bind<T>(ScriptableEventChannel<T> channel, Action<T> handler, int priority = 0)
        {
            if (!CanBind(channel, "an Event Channel"))
            {
                return;
            }

            _subscription = channel.Subscribe(handler, priority, this, GetType().Name);
        }

        protected virtual void OnDisable()
        {
            ReleaseSubscription();
        }

        // Drops any previous subscription; binding only happens in Play Mode with an assigned channel.
        private bool CanBind(UnityEngine.Object channel, string requirement)
        {
            ReleaseSubscription();

            if (!Application.isPlaying)
            {
                return false;
            }

            if (channel == null)
            {
                Debug.LogError(
                    $"{GetType().Name} requires {requirement}.",
                    this);
                return false;
            }

            return true;
        }

        private void ReleaseSubscription()
        {
            _subscription?.Dispose();
            _subscription = null;
        }
    }
}
