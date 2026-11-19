using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Core.Application
{
    internal sealed class Application : IApplication, IShutdownCleanupState
    {
        private readonly IServiceResolver _serviceResolver;
        private readonly object _shutdownLock = new object();
        private readonly List<IApplicationShutdownHandler> _pendingShutdownHandlers =
            new List<IApplicationShutdownHandler>();
        private readonly List<Exception> _terminalShutdownFailures = new List<Exception>();

        private Task _shutdownTask;
        private bool _shutdownHandlersInitialized;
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

        public bool HasPendingCleanup
        {
            get
            {
                lock (_shutdownLock)
                {
                    return _pendingShutdownHandlers.Count > 0;
                }
            }
        }

        public Task ShutdownAsync(
            CancellationToken cancellationToken = default)
        {
            Task shutdownTask;
            TaskCompletionSource<bool> completion = null;

            lock (_shutdownLock)
            {
                ThrowIfDisposed();

                if (_shutdownTask == null ||
                    (_shutdownTask.IsCompleted && _pendingShutdownHandlers.Count > 0))
                {
                    completion = new TaskCompletionSource<bool>(
                        TaskCreationOptions.RunContinuationsAsynchronously);
                    _shutdownTask = completion.Task;
                }

                shutdownTask = _shutdownTask;
            }

            if (completion != null)
            {
                // Publish the shared attempt before invoking user handlers.
                _ = CompleteShutdownAsync(completion);
            }

            return AwaitWithCancellationAsync(
                shutdownTask,
                cancellationToken);
        }

        private async Task CompleteShutdownAsync(TaskCompletionSource<bool> completion)
        {
            try
            {
                await ShutdownHandlersAsync();
                completion.TrySetResult(true);
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        }

        private async Task ShutdownHandlersAsync()
        {
            if (!_shutdownHandlersInitialized)
            {
                IReadOnlyList<IApplicationShutdownHandler> handlers =
                    Services.GetServices<IApplicationShutdownHandler>();
                lock (_shutdownLock)
                {
                    _pendingShutdownHandlers.AddRange(handlers);
                    _shutdownHandlersInitialized = true;
                }
            }

            List<Exception> pendingFailures = new List<Exception>();
            for (int index = _pendingShutdownHandlers.Count - 1;
                 index >= 0;
                 index--)
            {
                IApplicationShutdownHandler handler = _pendingShutdownHandlers[index];
                Exception failure = null;
                try
                {
                    await handler.ShutdownAsync(CancellationToken.None);
                }
                catch (Exception exception)
                {
                    failure = exception;
                }

                bool pending = handler is IShutdownCleanupState cleanup &&
                               cleanup.HasPendingCleanup;
                if (pending)
                {
                    pendingFailures.Add(failure ?? new InvalidOperationException(
                        $"Shutdown handler '{handler.GetType().FullName}' still owns cleanup."));
                    // Earlier registrations may own this handler's dependencies.
                    // Keep them alive until the pending owner can finish.
                    break;
                }

                lock (_shutdownLock)
                {
                    _pendingShutdownHandlers.RemoveAt(index);
                }

                if (failure != null)
                {
                    lock (_shutdownLock)
                    {
                        _terminalShutdownFailures.Add(failure);
                    }
                }
            }

            List<Exception> exceptions;
            lock (_shutdownLock)
            {
                exceptions = new List<Exception>(_terminalShutdownFailures);
            }

            if (exceptions.Count > 0 || pendingFailures.Count > 0)
            {
                exceptions.AddRange(pendingFailures);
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
                    // Owner cleanup keeps running after caller cancellation.
                    // Observe its eventual fault so it is not left unobserved.
                    _ = task.ContinueWith(
                        observed =>
                        {
                            _ = observed.Exception;
                        },
                        TaskContinuationOptions.OnlyOnFaulted |
                        TaskContinuationOptions.ExecuteSynchronously);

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

                if (_pendingShutdownHandlers.Count > 0)
                {
                    throw new InvalidOperationException(
                        "Application still owns pending shutdown cleanup. " +
                        "Continue ShutdownAsync before disposing the application.");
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
