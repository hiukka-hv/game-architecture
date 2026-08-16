using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Events
{
    public abstract class ScriptableVariableListener : MonoBehaviour
    {
        private IScriptableSubscription _subscription;

        protected void Bind<T>(
            ScriptableVariable<T> variable,
            Action<T> handler,
            bool invokeCurrentValueOnEnable,
            int priority = 0)
        {
            ReleaseSubscription();

            if (!Application.isPlaying)
            {
                return;
            }

            if (variable == null)
            {
                Debug.LogError(
                    $"{GetType().Name} requires a Variable asset.",
                    this);
                return;
            }

            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            _subscription = variable.SubscribeChanged(
                handler,
                priority,
                this,
                GetType().Name);

            if (invokeCurrentValueOnEnable)
            {
                handler(variable.Value);
            }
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
