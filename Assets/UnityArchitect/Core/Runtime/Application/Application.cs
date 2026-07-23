using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Core.Application
{
    internal sealed class Application : IApplication
    {
        private readonly IServiceResolver _serviceResolver;
        private readonly object _shutdownLock = new object();

        private Task _shutdownTask;
        private bool _disposed;

        public IServiceProvider Services { get; }

        internal Application(
            IServiceResolver serviceResolver)
        {
            _serviceResolver = serviceResolver
                ?? throw new ArgumentNullException(
                    nameof(serviceResolver));

            Services = serviceResolver;
        }

        public Task ShutdownAsync(
            CancellationToken cancellationToken = default)
        {
            Task shutdownTask;

            lock (_shutdownLock)
            {
                ThrowIfDisposed();

                if (_shutdownTask == null)
                {
                    _shutdownTask =
                        ShutdownHandlersAsync();
                }

                shutdownTask = _shutdownTask;
            }

            return AwaitWithCancellationAsync(
                shutdownTask,
                cancellationToken);
        }

        private async Task ShutdownHandlersAsync()
        {
            IReadOnlyList<IApplicationShutdownHandler> handlers =
                Services.GetServices<IApplicationShutdownHandler>();

            List<Exception> exceptions = null;

            for (int index = handlers.Count - 1;
                 index >= 0;
                 index--)
            {
                try
                {
                    await handlers[index]
                        .ShutdownAsync(CancellationToken.None);
                }
                catch (Exception exception)
                {
                    if (exceptions == null)
                    {
                        exceptions = new List<Exception>();
                    }

                    exceptions.Add(exception);
                }
            }

            if (exceptions != null)
            {
                throw new AggregateException(
                    "One or more application services failed during shutdown.",
                    exceptions);
            }
        }

        private static async Task AwaitWithCancellationAsync(
            Task task,
            CancellationToken cancellationToken)
        {
            if (!cancellationToken.CanBeCanceled ||
                task.IsCompleted)
            {
                await task;
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();

            TaskCompletionSource<bool> cancellation =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            using (cancellationToken.Register(
                       state =>
                           ((TaskCompletionSource<bool>)state)
                           .TrySetResult(true),
                       cancellation))
            {
                Task completed = await Task.WhenAny(
                    task,
                    cancellation.Task);

                if (!ReferenceEquals(completed, task))
                {
                    throw new OperationCanceledException(
                        cancellationToken);
                }
            }

            await task;
        }

        public void Dispose()
        {
            lock (_shutdownLock)
            {
                if (_disposed)
                {
                    return;
                }

                if (_shutdownTask != null &&
                    !_shutdownTask.IsCompleted)
                {
                    throw new InvalidOperationException(
                        "Application shutdown is still running. Await " +
                        "ShutdownAsync before disposing the application.");
                }

                _disposed = true;
            }

            _serviceResolver.Dispose();
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(Application));
            }
        }
    }
}
