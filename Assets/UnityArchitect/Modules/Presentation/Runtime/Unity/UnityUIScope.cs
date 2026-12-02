using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.Lifecycle;
using UnityArchitect.Systems.Presentation;

namespace UnityArchitect.Platforms.Unity.Presentation
{
    /// <summary>
    /// Coordinates the ordered lifecycle of UI participants owned by the
    /// nearest scope in a hierarchy.
    /// </summary>
    [AddComponentMenu("Unity Architect/Presentation/UI Scope")]
    [DisallowMultipleComponent]
    public sealed class UnityUIScope :
        MonoBehaviour,
        IScopeLifecycleParticipant,
        IDisposable
    {
        private IUiScopeParticipant[] _participants;
        private bool _initialized;
        private bool _entered;
        private bool _disposed;

        public bool IsInitialized => _initialized;

        public bool IsEntered => _entered;

        public int ParticipantCount => _participants?.Length ?? 0;

        public void Initialize(IServiceProvider serviceProvider)
        {
            ThrowIfDisposed();

            if (_initialized)
            {
                return;
            }

            if (serviceProvider == null)
            {
                throw new ArgumentNullException(nameof(serviceProvider));
            }

            IUiScopeParticipant[] participants = DiscoverParticipants();
            int initializedCount = 0;

            try
            {
                for (int index = 0; index < participants.Length; index++)
                {
                    initializedCount++;
                    participants[index].Initialize(serviceProvider);
                }

                _participants = participants;
                _initialized = true;
            }
            catch (Exception initializationException)
            {
                var exceptions = new List<Exception> { initializationException };
                RunInReverse(participants, initializedCount, participant => participant.Dispose(), ref exceptions);

                _participants = null;
                _initialized = false;
                _entered = false;
                _disposed = true;

                if (exceptions.Count == 1)
                {
                    throw;
                }

                throw new AggregateException(
                    $"UI scope '{name}' failed during initialization and " +
                    "cleanup.",
                    exceptions);
            }
        }

        public void Enter()
        {
            ThrowIfDisposed();

            if (!_initialized)
            {
                throw new InvalidOperationException(
                    $"UI scope '{name}' must be initialized before entering.");
            }

            if (_entered)
            {
                return;
            }

            int enteredCount = 0;

            try
            {
                for (int index = 0; index < _participants.Length; index++)
                {
                    enteredCount++;
                    _participants[index].Enter();
                }

                _entered = true;
            }
            catch (Exception enterException)
            {
                var exceptions = new List<Exception> { enterException };
                RunInReverse(_participants, enteredCount, participant => participant.Exit(), ref exceptions);

                _entered = false;

                if (exceptions.Count == 1)
                {
                    throw;
                }

                throw new AggregateException(
                    $"UI scope '{name}' failed during enter and rollback.",
                    exceptions);
            }
        }

        public void Exit()
        {
            if (_disposed || !_entered)
            {
                return;
            }

            List<Exception> exceptions = null;
            RunInReverse(_participants, _participants.Length, participant => participant.Exit(), ref exceptions);

            _entered = false;

            if (exceptions != null)
            {
                throw new AggregateException(
                    $"UI scope '{name}' failed during exit.",
                    exceptions);
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            List<Exception> exceptions = null;

            try
            {
                Exit();
            }
            catch (Exception exception)
            {
                AddException(ref exceptions, exception);
            }

            if (_participants != null)
            {
                RunInReverse(_participants, _participants.Length, participant => participant.Dispose(), ref exceptions);
            }

            _participants = null;
            _initialized = false;
            _entered = false;
            _disposed = true;

            if (exceptions != null)
            {
                throw new AggregateException(
                    $"UI scope '{name}' failed during disposal.",
                    exceptions);
            }
        }

        private void OnDestroy()
        {
            Dispose();
        }

        private IUiScopeParticipant[] DiscoverParticipants()
        {
            MonoBehaviour[] components =
                GetComponentsInChildren<MonoBehaviour>(true);
            List<IUiScopeParticipant> participants =
                new List<IUiScopeParticipant>();

            for (int index = 0; index < components.Length; index++)
            {
                MonoBehaviour component = components[index];
                if (!(component is IUiScopeParticipant participant))
                {
                    continue;
                }

                UnityUIScope nearest =
                    component.GetComponentInParent<UnityUIScope>(true);
                if (ReferenceEquals(nearest, this))
                {
                    participants.Add(participant);
                }
            }

            participants.Sort(CompareParticipants);
            return participants.ToArray();
        }

        private static int CompareParticipants(IUiScopeParticipant left, IUiScopeParticipant right)
        {
            int orderComparison = left.Order.CompareTo(right.Order);
            if (orderComparison != 0)
            {
                return orderComparison;
            }

            string leftType = left.GetType().FullName ?? string.Empty;
            string rightType = right.GetType().FullName ?? string.Empty;
            return string.CompareOrdinal(leftType, rightType);
        }

        /// <summary>Runs the action on the first <paramref name="count"/> items, last first, and collects failures.</summary>
        private static void RunInReverse(
            IUiScopeParticipant[] items,
            int count,
            Action<IUiScopeParticipant> action,
            ref List<Exception> exceptions)
        {
            for (int index = count - 1; index >= 0; index--)
            {
                try
                {
                    action(items[index]);
                }
                catch (Exception exception)
                {
                    AddException(ref exceptions, exception);
                }
            }
        }

        private static void AddException(ref List<Exception> exceptions, Exception exception)
        {
            if (exceptions == null)
            {
                exceptions = new List<Exception>();
            }

            exceptions.Add(exception);
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(name);
            }
        }
    }
}
