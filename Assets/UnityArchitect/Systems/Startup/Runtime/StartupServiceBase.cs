using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Startup
{
    internal abstract class StartupServiceBase :
        IStartupService,
        IDisposable
    {
        private readonly IReadOnlyList<IStartupTask> _tasks;
        private readonly SemaphoreSlim _gate;
        private readonly CancellationTokenSource _shutdownSource;

        private volatile bool _isRunning;
        private volatile bool _isCompleted;
        private volatile bool _isDisposed;
        private int _nextTaskIndex;

        public bool IsRunning =>
            _isRunning;

        public bool IsCompleted =>
            _isCompleted;

        protected StartupServiceBase(
            IReadOnlyList<IStartupTask> tasks)
        {
            _tasks = tasks
                ?? throw new ArgumentNullException(
                    nameof(tasks));

            _gate =
                new SemaphoreSlim(1, 1);

            _shutdownSource =
                new CancellationTokenSource();
        }

        public async Task InitializeAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            if (_isCompleted)
            {
                return;
            }

            using (CancellationTokenSource operationSource =
                   CancellationTokenSource.CreateLinkedTokenSource(
                       cancellationToken,
                       _shutdownSource.Token))
            {
                CancellationToken operationToken =
                    operationSource.Token;

                await _gate.WaitAsync(
                    operationToken);

                try
                {
                    ThrowIfDisposed();

                    if (_isCompleted)
                    {
                        return;
                    }

                    _isRunning = true;

                    while (_nextTaskIndex < _tasks.Count)
                    {
                        operationToken.ThrowIfCancellationRequested();

                        IStartupTask task =
                            _tasks[_nextTaskIndex];

                        if (task == null)
                        {
                            throw new InvalidOperationException(
                                $"Startup task at index {_nextTaskIndex} is null.");
                        }

                        await task.ExecuteAsync(
                            operationToken);

                        _nextTaskIndex++;
                    }

                    _isCompleted = true;
                }
                finally
                {
                    _isRunning = false;
                    _gate.Release();
                }
            }
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            _shutdownSource.Cancel();
        }

        private void ThrowIfDisposed()
        {
            if (_isDisposed)
            {
                throw new ObjectDisposedException(
                    GetType().FullName);
            }
        }
    }
}
