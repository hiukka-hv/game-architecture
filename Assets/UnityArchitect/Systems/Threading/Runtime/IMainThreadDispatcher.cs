using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Threading
{
    public interface IMainThreadDispatcher
    {
        bool IsMainThread { get; }

        int PendingCount { get; }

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
