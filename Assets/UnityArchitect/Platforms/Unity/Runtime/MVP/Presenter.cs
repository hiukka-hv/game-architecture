using System;

namespace UnityArchitect.Platforms.Unity.MVP
{
    public abstract class Presenter<TView> :
        IPresenter
        where TView : class, IView
    {
        protected TView View { get; }

        public bool IsInitialized { get; private set; }

        public bool IsActive { get; private set; }

        public bool IsDisposed { get; private set; }

        protected Presenter(
            TView view)
        {
            View = view
                ?? throw new ArgumentNullException(nameof(view));
        }

        public void Initialize()
        {
            ThrowIfDisposed();

            if (IsInitialized)
            {
                return;
            }

            OnInitialize();

            IsInitialized = true;
        }

        public void Activate()
        {
            ThrowIfDisposed();

            if (!IsInitialized)
            {
                throw new InvalidOperationException(
                    $"Presenter '{GetType().FullName}' must be initialized " +
                    "before activation.");
            }

            if (IsActive)
            {
                return;
            }

            OnActivate();

            IsActive = true;
        }

        public void Deactivate()
        {
            if (IsDisposed || !IsActive)
            {
                return;
            }

            try
            {
                OnDeactivate();
            }
            finally
            {
                IsActive = false;
            }
        }

        public void Dispose()
        {
            if (IsDisposed)
            {
                return;
            }

            Exception lifecycleException = null;

            try
            {
                Deactivate();
            }
            catch (Exception exception)
            {
                lifecycleException = exception;
            }

            try
            {
                OnDispose();
            }
            catch (Exception exception)
            {
                if (lifecycleException == null)
                {
                    lifecycleException = exception;
                }
                else
                {
                    lifecycleException =
                        new AggregateException(
                            lifecycleException,
                            exception);
                }
            }
            finally
            {
                IsInitialized = false;
                IsActive = false;
                IsDisposed = true;
            }

            if (lifecycleException != null)
            {
                throw lifecycleException;
            }
        }

        protected virtual void OnInitialize()
        {
        }

        protected virtual void OnActivate()
        {
        }

        protected virtual void OnDeactivate()
        {
        }

        protected virtual void OnDispose()
        {
        }

        private void ThrowIfDisposed()
        {
            if (IsDisposed)
            {
                throw new ObjectDisposedException(
                    GetType().FullName);
            }
        }
    }
}