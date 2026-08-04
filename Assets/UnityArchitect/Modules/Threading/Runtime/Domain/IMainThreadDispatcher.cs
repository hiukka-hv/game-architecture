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
        void Post(
            Action action);

        Task InvokeAsync(
            Action action,
            CancellationToken cancellationToken = default);

        Task<TResult> InvokeAsync<TResult>(
            Func<TResult> function,
            CancellationToken cancellationToken = default);
    }
}
