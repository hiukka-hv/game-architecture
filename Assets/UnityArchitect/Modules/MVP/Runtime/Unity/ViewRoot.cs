using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.Lifecycle;

namespace UnityArchitect.Platforms.Unity.MVP
{
    /// <summary>
    /// Owns the presenters for one serialized view hierarchy and coordinates
    /// their lifecycle with the containing scene root.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ViewRoot :
        MonoBehaviour,
        IScopeLifecycleParticipant
    {
        [SerializeField]
        private PresenterBinder[] binders;

        private PresenterCollection _presenters;
        private bool _initialized;
        private bool _entered;
        private bool _disposed;

        public bool IsInitialized =>
            _initialized;

        public bool IsDisposed =>
            _disposed;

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

            ValidateBinders();

            var presenters = new PresenterCollection();

            try
            {
                BuildPresenters(serviceProvider, presenters);
                presenters.Initialize();
                _presenters = presenters;
                _initialized = true;
            }
            catch (Exception initializationException)
            {
                _presenters = null;
                _initialized = false;
                ThrowAfterCleanup(presenters, initializationException);
                throw;
            }
        }

        private void BuildPresenters(IServiceProvider serviceProvider, PresenterCollection presenters)
        {
            if (binders == null)
            {
                return;
            }

            foreach (PresenterBinder binder in binders)
            {
                presenters.Add(binder.Build(serviceProvider));
            }
        }

        /// <summary>
        /// Disposes the half-built presenters. When that fails too, throws both failures together;
        /// otherwise returns so the caller can rethrow the original exception.
        /// </summary>
        private void ThrowAfterCleanup(PresenterCollection presenters, Exception initializationException)
        {
            try
            {
                presenters.Dispose();
            }
            catch (Exception cleanupException)
            {
                throw new AggregateException(
                    $"View root '{name}' failed during initialization and cleanup.",
                    initializationException,
                    cleanupException);
            }
        }

        public void Enter()
        {
            ThrowIfDisposed();

            if (!_initialized)
            {
                throw new InvalidOperationException(
                    $"View root '{name}' must be initialized before entering.");
            }

            if (_entered)
            {
                return;
            }

            if (isActiveAndEnabled)
            {
                try
                {
                    _presenters.Activate();
                }
                catch
                {
                    _entered = false;
                    throw;
                }
            }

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
                _presenters?.Deactivate();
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
                _presenters?.Dispose();
            }
            catch (Exception exception)
            {
                AddException(ref exceptions, exception);
            }
            finally
            {
                _presenters = null;
                _initialized = false;
                _entered = false;
                _disposed = true;
            }

            if (exceptions != null)
            {
                throw new AggregateException(
                    $"View root '{name}' failed during disposal.",
                    exceptions);
            }
        }

        private void OnEnable()
        {
            if (!_initialized || _disposed || !_entered)
            {
                return;
            }

            _presenters.Activate();
        }

        private void OnDisable()
        {
            if (!_initialized || _disposed || !_entered)
            {
                return;
            }

            _presenters.Deactivate();
        }

        private void OnDestroy()
        {
            Dispose();
        }

        private void ValidateBinders()
        {
            if (binders == null)
            {
                return;
            }

            HashSet<PresenterBinder> uniqueBinders =
                new HashSet<PresenterBinder>();

            for (int index = 0;
                 index < binders.Length;
                 index++)
            {
                PresenterBinder binder =
                    binders[index];

                if (binder == null)
                {
                    throw new InvalidOperationException(
                        $"View root '{name}' contains a null " +
                        $"presenter binder at index {index}.");
                }

                if (!uniqueBinders.Add(binder))
                {
                    throw new InvalidOperationException(
                        $"View root '{name}' contains presenter binder " +
                        $"'{binder.GetType().FullName}' more than once.");
                }

                ViewRoot actualOwner =
                    binder.GetComponentInParent<ViewRoot>(true);

                if (actualOwner != this)
                {
                    throw new InvalidOperationException(
                        $"Presenter binder '{binder.GetType().FullName}' " +
                        $"belongs to view root " +
                        $"'{GetObjectName(actualOwner)}', not '{name}'.");
                }
            }
        }

        private static string GetObjectName(ViewRoot value)
        {
            return value == null
                ? "none"
                : value.name;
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
