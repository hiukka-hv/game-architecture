using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace UnityArchitect.Platforms.Unity.Bootstrap
{
    public sealed partial class UnityApplicationBootstrap
    {
        public UniTask ShutdownAsync(CancellationToken cancellationToken = default)
        {
            TaskCompletionSource<bool> shutdownCompletion = null;
            Task shutdownTask;

            lock (_lifetimeLock)
            {
                if (_startupTask == null && Application == null)
                {
                    return UniTask.CompletedTask;
                }

                if (_shutdownTask == null || (_shutdownTask.IsCompleted && Application != null &&
                    (_shutdownPreparationPending || (Application is IShutdownCleanupState cleanup && cleanup.HasPendingCleanup))))
                {
                    shutdownCompletion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _shutdownTask = shutdownCompletion.Task;
                }

                shutdownTask = _shutdownTask;
            }

            if (shutdownCompletion != null)
            {
                CompleteShutdownAsync(shutdownCompletion).Forget(Debug.LogException);
            }

            return AwaitSharedTaskAsync(shutdownTask, cancellationToken);
        }

        private async UniTask CompleteShutdownAsync(TaskCompletionSource<bool> shutdownCompletion)
        {
            Exception failure = null;
            try
            {
                await ShutdownOwnedApplicationAsync();
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            // A destroyed Unity host can still own managed cleanup.
            lock (_lifetimeLock)
            {
                if (Application == null)
                {
                    Interlocked.CompareExchange(ref _instance, null, this);
                }
            }

            if (failure == null)
            {
                shutdownCompletion.TrySetResult(true);
            }
            else
            {
                shutdownCompletion.TrySetException(failure);
            }
        }

        private async Task ShutdownOwnedApplicationAsync()
        {
            List<Exception> exceptions = new List<Exception>();
            IApplication application = await StopStartupAsync(exceptions);

            if (application != null)
            {
                await PrepareOwnedShutdownAsync(application, exceptions);
                await ReleaseApplicationAsync(application, exceptions);
            }

            if (exceptions.Count > 0)
            {
                throw new AggregateException("Unity application failed during shutdown.", exceptions);
            }
        }

        private async Task<IApplication> StopStartupAsync(List<Exception> exceptions)
        {
            CancellationTokenSource startupCancellationSource;
            Task startupTask;

            lock (_lifetimeLock)
            {
                startupCancellationSource = _startupCancellationSource;
                startupTask = _startupTask;
            }

            try
            {
                startupCancellationSource?.Cancel();
            }
            catch (Exception exception)
            {
                exceptions.Add(exception);
            }

            if (startupTask != null)
            {
                try
                {
                    await startupTask;
                }
                catch (OperationCanceledException)
                    when (startupCancellationSource != null && startupCancellationSource.IsCancellationRequested)
                {
                }
                catch (Exception)
                {
                    // Startup failure stays observable through WaitForStartupAsync.
                }
            }

            IApplication application;

            lock (_lifetimeLock)
            {
                application = Application;

                if (ReferenceEquals(_startupCancellationSource, startupCancellationSource))
                {
                    _startupCancellationSource = null;
                }
            }

            startupCancellationSource?.Dispose();
            return application;
        }

        private async Task PrepareOwnedShutdownAsync(IApplication application, List<Exception> exceptions)
        {
            lock (_lifetimeLock)
            {
                _shutdownPreparationPending = true;
            }

            try
            {
                await PrepareShutdownAsync(application);
                await EnsureNeutralShutdownSceneAsync(application);
            }
            catch (Exception exception)
            {
                exceptions.Add(exception);
                throw new AggregateException(
                    "Unity application shutdown preparation failed; ownership is retained for retry.",
                    exceptions);
            }

            lock (_lifetimeLock)
            {
                _shutdownPreparationPending = false;
            }
        }

        private async Task ReleaseApplicationAsync(IApplication application, List<Exception> exceptions)
        {
            try
            {
                await application.ShutdownAsync(CancellationToken.None);
            }
            catch (Exception exception)
            {
                exceptions.Add(exception);
            }

            if (application is IShutdownCleanupState cleanup && cleanup.HasPendingCleanup)
            {
                return;
            }

            try
            {
                application.Dispose();
            }
            catch (Exception exception)
            {
                exceptions.Add(exception);
            }
            finally
            {
                lock (_lifetimeLock)
                {
                    Application = null;
                }
            }
        }

        private static async Task PrepareShutdownAsync(IApplication application)
        {
            await UniTask.SwitchToMainThread();
            IReadOnlyList<IUnityApplicationShutdownPreparation> participants =
                application.Services.GetServices<IUnityApplicationShutdownPreparation>();
            for (int index = participants.Count - 1; index >= 0; index--)
            {
                await UniTask.SwitchToMainThread();
                await participants[index].PrepareForShutdownAsync();
            }
        }

        private static async UniTask EnsureNeutralShutdownSceneAsync(IApplication application)
        {
            if (application == null)
            {
                throw new ArgumentNullException(nameof(application));
            }

            await UniTask.SwitchToMainThread();
            IInitialSceneReleaseService initialSceneReleaseService = application.Services.GetRequiredService<IInitialSceneReleaseService>();

            if (!initialSceneReleaseService.IsReleased)
            {
                return;
            }

            UnityScene shutdownScene = SceneManager.GetSceneByName(ShutdownSceneName);

            if (!shutdownScene.IsValid() || !shutdownScene.isLoaded)
            {
                shutdownScene = SceneManager.CreateScene(ShutdownSceneName);
            }

            if (!shutdownScene.IsValid() || !shutdownScene.isLoaded)
            {
                throw new InvalidOperationException("Unity did not create the neutral shutdown scene.");
            }

            if (SceneManager.GetActiveScene() != shutdownScene && !SceneManager.SetActiveScene(shutdownScene))
            {
                throw new InvalidOperationException("Unity could not activate the neutral shutdown scene.");
            }
        }
    }
}
