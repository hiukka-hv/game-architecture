using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Tracking
{
    /// <summary>
    /// Base of the tracking observers: subscribes to a service's events while the scope lives and unsubscribes
    /// when it shuts down, so no observer outlives what it listens to.
    /// </summary>
    public abstract class TrackingObserver : ISceneServiceLifetime
    {
        private bool _subscribed;

        public UniTask InitializeAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!_subscribed)
            {
                Subscribe();
                _subscribed = true;
            }

            return UniTask.CompletedTask;
        }

        public UniTask ShutdownAsync(CancellationToken cancellationToken = default)
        {
            if (_subscribed)
            {
                Unsubscribe();
                _subscribed = false;
            }

            return UniTask.CompletedTask;
        }

        protected abstract void Subscribe();

        protected abstract void Unsubscribe();

        /// <summary>Lowercase snake_case form of an enum value or id, for event parameters.</summary>
        protected static string ToSnakeCase(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            var builder = new System.Text.StringBuilder(value.Length + 4);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (char.IsUpper(c) && i > 0 && value[i - 1] != '_' && !char.IsUpper(value[i - 1]))
                {
                    builder.Append('_');
                }

                builder.Append(c == '-' || c == ' ' ? '_' : char.ToLowerInvariant(c));
            }

            return builder.ToString();
        }

        protected static Exception Missing(string name) => new ArgumentNullException(name);
    }
}
