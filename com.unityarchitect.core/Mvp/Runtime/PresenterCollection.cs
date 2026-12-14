using System;
using System.Collections.Generic;

namespace UnityArchitect.Platforms.Unity.MVP
{
    internal sealed class PresenterCollection :
        IDisposable
    {
        private readonly List<IPresenter> _presenters;

        private bool _initialized;
        private bool _active;
        private bool _disposed;

        public PresenterCollection()
        {
            _presenters =
                new List<IPresenter>();
        }

        public void Add(
            IPresenter presenter)
        {
            ThrowIfDisposed();

            if (_initialized)
            {
                throw new InvalidOperationException(
                    "Presenters cannot be added after initialization.");
            }

            if (presenter == null)
            {
                throw new ArgumentNullException(
                    nameof(presenter));
            }

            if (_presenters.Contains(presenter))
            {
                throw new InvalidOperationException(
                    $"Presenter '{presenter.GetType().FullName}' " +
                    "is already registered.");
            }

            _presenters.Add(
                presenter);
        }

        public void Initialize()
        {
            ThrowIfDisposed();

            if (_initialized)
            {
                return;
            }

            try
            {
                foreach (IPresenter presenter in _presenters)
                {
                    presenter.Initialize();
                }

                _initialized = true;
            }
            catch (Exception initializationException)
            {
                Exception cleanupException = null;

                try
                {
                    Dispose();
                }
                catch (Exception exception)
                {
                    cleanupException = exception;
                }

                if (cleanupException != null)
                {
                    throw new AggregateException(
                        "Presenter collection failed during initialization " +
                        "and cleanup.",
                        initializationException,
                        cleanupException);
                }

                throw;
            }
        }

        public void Activate()
        {
            ThrowIfDisposed();

            if (!_initialized)
            {
                throw new InvalidOperationException(
                    "Presenter collection must be initialized before activation.");
            }

            if (_active)
            {
                return;
            }

            int activatedCount = 0;

            try
            {
                foreach (IPresenter presenter in _presenters)
                {
                    activatedCount++;
                    presenter.Activate();
                }

                _active = true;
            }
            catch (Exception activationException)
            {
                Exception rollbackException =
                    DeactivateRange(
                    activatedCount);

                _active = false;

                if (rollbackException != null)
                {
                    throw new AggregateException(
                        "Presenter collection failed during activation " +
                        "and rollback.",
                        activationException,
                        rollbackException);
                }

                throw;
            }
        }

        public void Deactivate()
        {
            if (_disposed || !_active)
            {
                return;
            }

            Exception exception =
                DeactivateRange(
                    _presenters.Count);

            _active = false;

            if (exception != null)
            {
                throw exception;
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            List<Exception> exceptions =
                new List<Exception>();

            if (_active)
            {
                Exception deactivateException =
                    DeactivateRange(
                        _presenters.Count);

                if (deactivateException != null)
                {
                    exceptions.Add(
                        deactivateException);
                }
            }

            for (int index = _presenters.Count - 1;
                 index >= 0;
                 index--)
            {
                try
                {
                    _presenters[index].Dispose();
                }
                catch (Exception exception)
                {
                    exceptions.Add(
                        exception);
                }
            }

            _presenters.Clear();

            _initialized = false;
            _active = false;
            _disposed = true;

            if (exceptions.Count > 0)
            {
                throw new AggregateException(
                    "One or more presenters failed during disposal.",
                    exceptions);
            }
        }

        private Exception DeactivateRange(
            int count)
        {
            List<Exception> exceptions = null;

            for (int index = count - 1;
                 index >= 0;
                 index--)
            {
                try
                {
                    _presenters[index].Deactivate();
                }
                catch (Exception exception)
                {
                    if (exceptions == null)
                    {
                        exceptions =
                            new List<Exception>();
                    }

                    exceptions.Add(
                        exception);
                }
            }

            if (exceptions == null)
            {
                return null;
            }

            return new AggregateException(
                "One or more presenters failed during deactivation.",
                exceptions);
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    GetType().FullName);
            }
        }
    }
}
