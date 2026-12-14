using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Threading
{
    /// <summary>
    /// Marshals short operations to the Unity main thread.
    /// </summary>
    public interface IMainThreadDispatcher
    {
        /// <summary>
        /// Gets whether the calling thread is the Unity main thread.
        /// </summary>
        bool IsMainThread { get; }

        /// <summary>
        /// Attempts to enqueue a fire-and-forget operation without throwing
        /// when the dispatcher is full or shutting down.
        /// </summary>
        bool TryPost(Action action);

        /// <summary>
        /// Enqueues a fire-and-forget operation and fails fast when it cannot
        /// be accepted.
        /// </summary>
        void Post(Action action);

        /// <summary>
        /// Runs an action on the main thread; inline when already on it.
        /// </summary>
        Task InvokeAsync(Action action, CancellationToken cancellationToken = default);

        /// <summary>
        /// Runs a function on the main thread and returns its result; inline
        /// when already on it.
        /// </summary>
        Task<TResult> InvokeAsync<TResult>(Func<TResult> function, CancellationToken cancellationToken = default);
    }
}
