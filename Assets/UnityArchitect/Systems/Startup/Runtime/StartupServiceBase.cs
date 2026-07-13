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

        private bool _isRunning;
        private bool _isCompleted;
        private bool _isDisposed;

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
        }

        public async Task InitializeAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            if (_isCompleted)
            {
                return;
            }

            await _gate.WaitAsync(
                cancellationToken);

            try
            {
                ThrowIfDisposed();

                if (_isCompleted)
                {
                    return;
                }

                _isRunning = true;

                for (int index = 0;
                     index < _tasks.Count;
                     index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    IStartupTask task =
                        _tasks[index];

                    if (task == null)
                    {
                        throw new InvalidOperationException(
                            $"Startup task at index {index} is null.");
                    }

                    await task.ExecuteAsync(
                        cancellationToken);
                }

                _isCompleted = true;
            }
            finally
            {
                _isRunning = false;
                _gate.Release();
            }
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            _gate.Dispose();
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