using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Presentation;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Persistent.ApplicationUi
{
    internal sealed class ApplicationUiScopeLifetime : ISceneServiceLifetime
    {
        private readonly UnityUIScope _scope;
        private readonly IServiceProvider _serviceProvider;
        private bool _ownsScope;
        private Task _initialization;
        private Task _shutdown;

        public ApplicationUiScopeLifetime(UnityUIScope scope, IServiceProvider serviceProvider)
        {
            _scope = scope ?? throw new ArgumentNullException(nameof(scope));
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
        }

        public UniTask InitializeAsync(CancellationToken cancellationToken = default)
        {
            if (_shutdown != null)
            {
                throw new ObjectDisposedException(nameof(ApplicationUiScopeLifetime));
            }

            if (_initialization != null)
            {
                return _initialization.AsUniTask();
            }

            cancellationToken.ThrowIfCancellationRequested();
            TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _initialization = completion.Task;
            _ownsScope = true;
            try
            {
                _scope.Initialize(_serviceProvider);
                CheckAdmission(cancellationToken);
                _scope.Enter();
                CheckAdmission(cancellationToken);
                completion.TrySetResult(true);
            }
            catch (Exception initializationException)
            {
                _ownsScope = false;
                try
                {
                    _scope.Dispose();
                    completion.TrySetException(initializationException);
                }
                catch (Exception cleanupException)
                {
                    completion.TrySetException(new AggregateException("Application UI scope failed during initialization and cleanup.",
                        initializationException, cleanupException));
                }
            }

            return completion.Task.AsUniTask();
        }

        private void CheckAdmission(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (_shutdown != null)
            {
                throw new OperationCanceledException("Application UI initialization interrupted by shutdown.");
            }
        }

        public UniTask ShutdownAsync(CancellationToken cancellationToken = default)
        {
            if (_shutdown != null)
            {
                return _shutdown.AsUniTask();
            }
            if (_initialization == null && !_ownsScope)
            {
                return UniTask.CompletedTask;
            }

            TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _shutdown = completion.Task;
            _ = CompleteShutdownAsync(completion);
            return completion.Task.AsUniTask();
        }

        private async Task CompleteShutdownAsync(TaskCompletionSource<bool> completion)
        {
            try
            {
                if (_initialization != null)
                {
                    try
                    {
                        await _initialization;
                    }
                    catch (Exception)
                    {
                        // Initialization reports its own cleanup outcome.
                    }
                }

                if (_ownsScope)
                {
                    _ownsScope = false;
                    List<Exception> failures = new List<Exception>();
                    try
                    {
                        _scope.Exit();
                    }
                    catch (Exception exception)
                    {
                        failures.Add(exception);
                    }

                    try
                    {
                        _scope.Dispose();
                    }
                    catch (Exception exception)
                    {
                        failures.Add(exception);
                    }

                    if (failures.Count != 0)
                    {
                        throw new AggregateException("Application UI scope failed during shutdown.", failures);
                    }
                }

                completion.TrySetResult(true);
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        }
    }
}
