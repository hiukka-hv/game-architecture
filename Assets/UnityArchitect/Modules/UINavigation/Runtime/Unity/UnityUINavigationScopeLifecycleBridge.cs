using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.Lifecycle;
using UnityArchitect.Platforms.Unity.Presentation;
using UnityArchitect.Systems.Presentation;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    /// <summary>
    /// Initializes scope lifecycle participants owned by a dynamically loaded
    /// navigation target and activates them for the target lease lifetime.
    /// </summary>
    [AddComponentMenu(
        "Unity Architect/UI Navigation/UI Navigation Scope Lifecycle Bridge")]
    [DisallowMultipleComponent]
    public sealed class UnityUINavigationScopeLifecycleBridge :
        MonoBehaviour,
        IDisposable
    {
        [SerializeField]
        private MonoBehaviour[] participants =
            Array.Empty<MonoBehaviour>();

        private IScopeLifecycleParticipant[] _runtimeParticipants;
        private UnityUIScope _uiScope;
        private bool _initialized;
        private bool _entered;
        private bool _disposed;

        internal void Initialize(IServiceProvider serviceProvider)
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

            UnityUIScope uiScope = GetComponent<UnityUIScope>();
            IScopeLifecycleParticipant[] runtimeParticipants =
                ValidateAndSnapshot(uiScope);
            int initializedCount = 0;
            bool uiScopeAttempted = false;

            try
            {
                for (int index = 0;
                     index < runtimeParticipants.Length;
                     index++)
                {
                    initializedCount++;
                    runtimeParticipants[index].Initialize(serviceProvider);
                }

                if (uiScope != null)
                {
                    uiScopeAttempted = true;
                    uiScope.Initialize(serviceProvider);
                }

                _runtimeParticipants = runtimeParticipants;
                _uiScope = uiScope;
                _initialized = true;
            }
            catch (Exception initializationException)
            {
                List<Exception> exceptions =
                    new List<Exception> { initializationException };

                if (uiScopeAttempted)
                {
                    try
                    {
                        uiScope.Dispose();
                    }
                    catch (Exception cleanupException)
                    {
                        exceptions.Add(cleanupException);
                    }
                }

                for (int index = initializedCount - 1;
                     index >= 0;
                     index--)
                {
                    try
                    {
                        runtimeParticipants[index].Dispose();
                    }
                    catch (Exception cleanupException)
                    {
                        exceptions.Add(cleanupException);
                    }
                }

                _runtimeParticipants = null;
                _uiScope = null;
                _initialized = false;
                _entered = false;
                _disposed = true;

                if (exceptions.Count == 1)
                {
                    throw;
                }

                throw new AggregateException(
                    $"UI Navigation lifecycle bridge '{name}' failed " +
                    "during initialization and cleanup.",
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
                ExitScope();
            }
            catch (Exception exception)
            {
                AddException(ref exceptions, exception);
            }

            try
            {
                _uiScope?.Dispose();
            }
            catch (Exception exception)
            {
                AddException(ref exceptions, exception);
            }

            if (_runtimeParticipants != null)
            {
                for (int index = _runtimeParticipants.Length - 1;
                     index >= 0;
                     index--)
                {
                    try
                    {
                        _runtimeParticipants[index].Dispose();
                    }
                    catch (Exception exception)
                    {
                        AddException(ref exceptions, exception);
                    }
                }
            }

            _runtimeParticipants = null;
            _uiScope = null;
            _initialized = false;
            _entered = false;
            _disposed = true;

            if (exceptions != null)
            {
                throw new AggregateException(
                    $"UI Navigation lifecycle bridge '{name}' failed " +
                    "during disposal.",
                    exceptions);
            }
        }

        private void OnDestroy()
        {
            Dispose();
        }

        internal void EnterScope()
        {
            ThrowIfDisposed();

            if (!_initialized)
            {
                throw new InvalidOperationException(
                    $"UI Navigation lifecycle bridge '{name}' must be " +
                    "initialized before entering its scope.");
            }

            if (_entered)
            {
                return;
            }

            int enteredCount = 0;
            bool uiScopeAttempted = false;

            try
            {
                for (int index = 0;
                     index < _runtimeParticipants.Length;
                     index++)
                {
                    _runtimeParticipants[index].Enter();
                    enteredCount++;
                }

                if (_uiScope != null)
                {
                    uiScopeAttempted = true;
                    _uiScope.Enter();
                }

                _entered = true;
            }
            catch (Exception enterException)
            {
                List<Exception> exceptions =
                    new List<Exception> { enterException };

                if (uiScopeAttempted)
                {
                    try
                    {
                        _uiScope.Exit();
                    }
                    catch (Exception rollbackException)
                    {
                        exceptions.Add(rollbackException);
                    }
                }

                for (int index = enteredCount - 1;
                     index >= 0;
                     index--)
                {
                    try
                    {
                        _runtimeParticipants[index].Exit();
                    }
                    catch (Exception rollbackException)
                    {
                        exceptions.Add(rollbackException);
                    }
                }

                _entered = false;

                if (exceptions.Count == 1)
                {
                    throw;
                }

                throw new AggregateException(
                    $"UI Navigation lifecycle bridge '{name}' failed " +
                    "during enter and rollback.",
                    exceptions);
            }
        }

        internal void ExitScope()
        {
            if (_disposed || !_entered)
            {
                return;
            }

            List<Exception> exceptions = null;

            try
            {
                _uiScope?.Exit();
            }
            catch (Exception exception)
            {
                AddException(ref exceptions, exception);
            }

            for (int index = _runtimeParticipants.Length - 1;
                 index >= 0;
                 index--)
            {
                try
                {
                    _runtimeParticipants[index].Exit();
                }
                catch (Exception exception)
                {
                    AddException(ref exceptions, exception);
                }
            }

            _entered = false;

            if (exceptions != null)
            {
                throw new AggregateException(
                    $"UI Navigation lifecycle bridge '{name}' failed " +
                    "during exit.",
                    exceptions);
            }
        }

        private IScopeLifecycleParticipant[] ValidateAndSnapshot(
            UnityUIScope uiScope)
        {
            if (participants == null)
            {
                throw new InvalidOperationException(
                    $"UI Navigation lifecycle bridge '{name}' has a null " +
                    "legacy participant collection.");
            }

            if (participants.Length == 0 && uiScope == null)
            {
                throw new InvalidOperationException(
                    $"UI Navigation lifecycle bridge '{name}' requires " +
                    "a UnityUIScope or at least one legacy lifecycle " +
                    "participant.");
            }

            List<IScopeLifecycleParticipant> result =
                new List<IScopeLifecycleParticipant>(participants.Length);
            HashSet<MonoBehaviour> unique =
                new HashSet<MonoBehaviour>();

            for (int index = 0; index < participants.Length; index++)
            {
                MonoBehaviour participant = participants[index]
                    ?? throw new InvalidOperationException(
                        $"UI Navigation lifecycle bridge '{name}' contains " +
                        $"a missing participant at index {index}.");

                if (!unique.Add(participant))
                {
                    throw new InvalidOperationException(
                        $"UI Navigation lifecycle bridge '{name}' contains " +
                        $"participant '{participant.GetType().FullName}' " +
                        "more than once.");
                }

                if (participant != this &&
                    participant.gameObject != gameObject &&
                    !participant.transform.IsChildOf(transform))
                {
                    throw new InvalidOperationException(
                        $"Lifecycle participant " +
                        $"'{participant.GetType().FullName}' does not " +
                        $"belong to bridge '{name}'.");
                }

                IScopeLifecycleParticipant lifecycleParticipant =
                    participant as IScopeLifecycleParticipant
                    ?? throw new InvalidOperationException(
                        $"Component '{participant.GetType().FullName}' on " +
                        $"bridge '{name}' does not implement " +
                        $"{nameof(IScopeLifecycleParticipant)}.");

                if (uiScope != null &&
                    participant is IUiScopeParticipant)
                {
                    UnityUIScope nearestScope =
                        participant.GetComponentInParent<UnityUIScope>(true);

                    if (ReferenceEquals(nearestScope, uiScope))
                    {
                        continue;
                    }

                    throw new InvalidOperationException(
                        $"UI participant " +
                        $"'{participant.GetType().FullName}' is owned by " +
                        "a different UnityUIScope and cannot also be a " +
                        $"legacy participant of bridge '{name}'.");
                }

                result.Add(lifecycleParticipant);
            }

            return result.ToArray();
        }

        private static void AddException(
            ref List<Exception> exceptions,
            Exception exception)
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
