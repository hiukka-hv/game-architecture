using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Core.Async
{
    /// <summary>
    /// Lets a caller stop waiting for a task without cancelling the task itself.
    /// </summary>
    public static class TaskCancellation
    {
        /// <summary>
        /// Waits for <paramref name="task"/> but throws <see cref="OperationCanceledException"/> as soon as
        /// <paramref name="cancellationToken"/> is cancelled, leaving the task running. The continuation does not
        /// capture the synchronization context.
        /// </summary>
        /// <param name="task">Task to observe; must not be null.</param>
        /// <param name="cancellationToken">Token that ends the wait.</param>
        /// <param name="onAbandoned">
        /// Optional callback invoked with the task when the wait is abandoned, so the owner can observe a later fault.
        /// </param>
        public static async Task WaitForCallerAsync(
            Task task,
            CancellationToken cancellationToken,
            Action<Task> onAbandoned = null)
        {
            if (task == null)
            {
                throw new ArgumentNullException(nameof(task));
            }

            if (!cancellationToken.CanBeCanceled || task.IsCompleted)
            {
                await task.ConfigureAwait(false);
                return;
            }

            var cancellation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (cancellationToken.Register(
                       state => ((TaskCompletionSource<bool>)state).TrySetResult(true),
                       cancellation))
            {
                if (task != await Task.WhenAny(task, cancellation.Task).ConfigureAwait(false))
                {
                    onAbandoned?.Invoke(task);
                    throw new OperationCanceledException(cancellationToken);
                }
            }

            await task.ConfigureAwait(false);
        }

        /// <summary>
        /// Generic form of <see cref="WaitForCallerAsync(Task, CancellationToken, Action{Task})"/> that returns the
        /// task result.
        /// </summary>
        /// <typeparam name="T">Task result type.</typeparam>
        /// <param name="task">Task to observe; must not be null.</param>
        /// <param name="cancellationToken">Token that ends the wait.</param>
        /// <returns>The task result.</returns>
        public static async Task<T> WaitForCallerAsync<T>(Task<T> task, CancellationToken cancellationToken)
        {
            await WaitForCallerAsync((Task)task, cancellationToken).ConfigureAwait(false);
            return await task.ConfigureAwait(false);
        }
    }
}
