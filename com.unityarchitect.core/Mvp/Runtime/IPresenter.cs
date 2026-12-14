using System;

namespace UnityArchitect.Platforms.Unity.MVP
{
    /// <summary>
    /// Defines the synchronous lifecycle of a scene-owned presenter.
    /// Implementations must make successful repeated lifecycle calls safe and
    /// leave no active subscriptions after disposal.
    /// </summary>
    public interface IPresenter : IDisposable
    {
        /// <summary>
        /// Gets whether initialization completed successfully.
        /// </summary>
        bool IsInitialized { get; }

        /// <summary>
        /// Gets whether the presenter is currently active.
        /// </summary>
        bool IsActive { get; }

        /// <summary>
        /// Gets whether ownership has been released permanently.
        /// </summary>
        bool IsDisposed { get; }

        /// <summary>
        /// Creates subscriptions and prepares the presenter for activation.
        /// </summary>
        void Initialize();

        /// <summary>
        /// Starts active presentation behavior after initialization.
        /// </summary>
        void Activate();

        /// <summary>
        /// Stops active presentation behavior without releasing ownership.
        /// </summary>
        void Deactivate();
    }
}
