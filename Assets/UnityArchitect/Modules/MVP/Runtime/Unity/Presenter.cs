using System;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace UnityArchitect.Platforms.Unity.MVP
{
    /// <summary>
    /// Provides an idempotent presenter lifecycle with rollback and
    /// best-effort cleanup for initialization, activation, and disposal.
    /// <see cref="LifetimeToken"/> is cancelled once disposal has run, so async work started by a presenter stops with it.
    /// </summary>
    /// <typeparam name="TView">The presenter-owned view contract.</typeparam>
    public abstract class Presenter<TView> :
        IPresenter
        where TView : class, IPresenterView
    {
        private readonly CancellationTokenSource _lifetimeSource = new CancellationTokenSource();

        protected TView View { get; }

        /// <summary>Cancelled after <see cref="OnDispose"/> returns; stays valid for checking after disposal.</summary>
        protected CancellationToken LifetimeToken { get; }

        public bool IsInitialized { get; private set; }

        public bool IsActive { get; private set; }

        public bool IsDisposed { get; private set; }

        protected Presenter(
            TView view)
        {
            View = view
                ?? throw new ArgumentNullException(nameof(view));
            LifetimeToken = _lifetimeSource.Token;
        }

        public void Initialize()
        {
            ThrowIfDisposed();

            if (IsInitialized)
            {
                return;
            }

            try
            {
                OnInitialize();
                IsInitialized = true;
            }
            catch (Exception initializationException)
            {
                Exception failure = initializationException;
                try
                {
                    OnDispose();
                }
                catch (Exception cleanupException)
                {
                    failure = new AggregateException(
                        $"Presenter '{GetType().FullName}' failed during initialization and cleanup.",
                        initializationException,
                        cleanupException);
                }
                finally
                {
                    IsInitialized = false;
                    IsActive = false;
                    IsDisposed = true;
                }

                Exception lifetimeFailure = ReleaseLifetime();
                if (lifetimeFailure != null)
                {
                    failure = new AggregateException(failure, lifetimeFailure);
                }

                if (ReferenceEquals(failure, initializationException))
                {
                    ExceptionDispatchInfo.Capture(initializationException).Throw();
                }

                throw failure;
            }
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

            try
            {
                OnActivate();
                IsActive = true;
            }
            catch (Exception activationException)
            {
                try
                {
                    OnDeactivate();
                }
                catch (Exception rollbackException)
                {
                    throw new AggregateException(
                        $"Presenter '{GetType().FullName}' failed during activation and rollback.",
                        activationException,
                        rollbackException);
                }
                finally
                {
                    IsActive = false;
                }

                ExceptionDispatchInfo
                    .Capture(activationException)
                    .Throw();

                throw;
            }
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

            Exception lifetimeFailure = ReleaseLifetime();
            if (lifetimeFailure != null)
            {
                lifecycleException = lifecycleException == null
                    ? lifetimeFailure
                    : new AggregateException(lifecycleException, lifetimeFailure);
            }

            if (lifecycleException != null)
            {
                throw lifecycleException;
            }
        }

        /// <summary>
        /// Creates subscriptions and prepares state. If this throws,
        /// <see cref="OnDispose"/> is invoked to clean partial work.
        /// </summary>
        protected virtual void OnInitialize()
        {
        }

        /// <summary>
        /// Starts active behavior. If this throws,
        /// <see cref="OnDeactivate"/> is invoked as rollback.
        /// </summary>
        protected virtual void OnActivate()
        {
        }

        /// <summary>
        /// Stops active or partially activated behavior.
        /// </summary>
        protected virtual void OnDeactivate()
        {
        }

        /// <summary>
        /// Releases all owned resources and subscriptions. This hook must be
        /// safe after partial initialization and before initialization.
        /// </summary>
        protected virtual void OnDispose()
        {
        }

        // Returns the failure of a throwing cancellation callback instead of letting it replace the
        // lifecycle exception; the source is disposed either way.
        private Exception ReleaseLifetime()
        {
            try
            {
                _lifetimeSource.Cancel();
                return null;
            }
            catch (Exception exception)
            {
                return exception;
            }
            finally
            {
                _lifetimeSource.Dispose();
            }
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
