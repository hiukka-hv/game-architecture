using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.MVP
{
    [DisallowMultipleComponent]
    public sealed class ViewRoot :
        MonoBehaviour,
        IDisposable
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

        public void Initialize(
            IServiceProvider serviceProvider)
        {
            ThrowIfDisposed();

            if (_initialized)
            {
                return;
            }

            if (serviceProvider == null)
            {
                throw new ArgumentNullException(
                    nameof(serviceProvider));
            }

            ValidateBinders();

            PresenterCollection presenters =
                new PresenterCollection();

            try
            {
                if (binders != null)
                {
                    foreach (PresenterBinder binder in binders)
                    {
                        IPresenter presenter =
                            binder.Build(
                                serviceProvider);

                        presenters.Add(
                            presenter);
                    }
                }

                presenters.Initialize();

                _presenters = presenters;
                _initialized = true;

            }
            catch
            {
                _presenters = null;
                _initialized = false;

                try
                {
                    presenters.Dispose();
                }
                catch
                {
                    // Preserve the original initialization exception.
                }

                throw;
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

            _entered = true;

            if (isActiveAndEnabled)
            {
                _presenters.Activate();
            }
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

            try
            {
                Exit();
                _presenters?.Dispose();
            }
            finally
            {
                _presenters = null;
                _initialized = false;
                _entered = false;
                _disposed = true;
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

                if (!binder.transform.IsChildOf(transform) &&
                    binder.gameObject != gameObject)
                {
                    throw new InvalidOperationException(
                        $"Presenter binder '{binder.GetType().FullName}' " +
                        $"does not belong to view root '{name}'.");
                }
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    name);
            }
        }
    }
}
