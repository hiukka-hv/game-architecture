using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Presentation;

namespace UnityArchitect.Platforms.Unity.Presentation.MVP
{
    /// <summary>
    /// Runs the MVP <see cref="ViewRoot"/> inside a UI scope so presenters follow the screen lifecycle.
    /// </summary>
    [AddComponentMenu(
        "Unity Architect/Presentation/MVP UI Scope Participant")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ViewRoot))]
    public sealed class UnityMvpUiScopeParticipant :
        MonoBehaviour,
        IUiScopeParticipant
    {
        private const int PresenterOrder = 100;

        [SerializeField]
        private ViewRoot viewRoot;

        private ViewRoot _runtimeViewRoot;
        private bool _initialized;
        private bool _entered;
        private bool _disposed;

        public ViewRoot ViewRoot => viewRoot;

        public int Order => PresenterOrder;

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

            ViewRoot ownedViewRoot = ResolveOwnedViewRoot();
            _runtimeViewRoot = ownedViewRoot;
            ownedViewRoot.Initialize(serviceProvider);
            _initialized = true;
        }

        public void Enter()
        {
            ThrowIfDisposed();

            if (!_initialized)
            {
                throw new InvalidOperationException(
                    $"MVP UI participant '{name}' must be initialized " +
                    "before entering.");
            }

            if (_entered)
            {
                return;
            }

            _runtimeViewRoot.Enter();
            _entered = true;
        }

        public void Exit()
        {
            if (_disposed || !_entered)
            {
                return;
            }

            try
            {
                _runtimeViewRoot.Exit();
            }
            finally
            {
                _entered = false;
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

            try
            {
                _runtimeViewRoot?.Dispose();
            }
            catch (Exception exception)
            {
                AddException(ref exceptions, exception);
            }
            finally
            {
                _runtimeViewRoot = null;
                _initialized = false;
                _entered = false;
                _disposed = true;
            }

            if (exceptions != null)
            {
                throw new AggregateException(
                    $"MVP UI participant '{name}' failed during disposal.",
                    exceptions);
            }
        }

        private void Reset()
        {
            viewRoot = GetComponent<ViewRoot>();
        }

        private void OnDestroy()
        {
            Dispose();
        }

        private ViewRoot ResolveOwnedViewRoot()
        {
            ViewRoot ownedViewRoot = viewRoot;
            if (ownedViewRoot == null)
            {
                ownedViewRoot = GetComponent<ViewRoot>();
                viewRoot = ownedViewRoot;
            }

            if (ownedViewRoot == null)
            {
                throw new InvalidOperationException(
                    $"MVP UI participant '{name}' requires a ViewRoot on " +
                    "the same GameObject.");
            }

            if (ownedViewRoot.gameObject != gameObject)
            {
                throw new InvalidOperationException(
                    $"MVP UI participant '{name}' can own only the " +
                    "ViewRoot on its own GameObject.");
            }

            return ownedViewRoot;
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
