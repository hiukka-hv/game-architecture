using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Loading;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Scene;

namespace Game.Gameplay
{
    internal sealed class GameplayFlow :
        IGameplayFlow,
        IGameplayFlowHost,
        IApplicationShutdownHandler,
        IDisposable
    {
        private readonly GameplayConfig _config;
        private readonly ISceneService _scenes;
        private readonly IResourceService _resources;
        private readonly IUnityResourceService _unityResources;
        private readonly ITransitionService _transitions;
        private readonly TransitionConfig _transitionConfig;
        private readonly IInputService _input;
        private readonly ILoadingFlow _loading;
        private readonly ILogService _logging;
        private readonly SemaphoreSlim _operationGate =
            new SemaphoreSlim(1, 1);
        private readonly CancellationTokenSource _shutdownSource =
            new CancellationTokenSource();
        private readonly object _viewLock = new object();
        private readonly object _lifecycleLock = new object();

        private UniTaskCompletionSource<IGameplayView> _viewSource =
            CreateViewSource();
        private Task _shutdownTask;
        private IGameplayView _view;
        private IUnityResourceInstanceHandle _levelInstance;
        private bool _isGameplayActive;
        private bool _disposed;

        public bool IsGameplayActive => _isGameplayActive;

        public GameplayFlow(
            GameplayConfig config,
            ISceneService scenes,
            IResourceService resources,
            IUnityResourceService unityResources,
            ITransitionService transitions,
            TransitionConfig transitionConfig,
            IInputService input,
            ILoadingFlow loading,
            ILogService logging)
        {
            _config = config
                ?? throw new ArgumentNullException(nameof(config));
            _scenes = scenes
                ?? throw new ArgumentNullException(nameof(scenes));
            _resources = resources
                ?? throw new ArgumentNullException(nameof(resources));
            _unityResources = unityResources
                ?? throw new ArgumentNullException(nameof(unityResources));
            _transitions = transitions
                ?? throw new ArgumentNullException(nameof(transitions));
            _transitionConfig = transitionConfig
                ?? throw new ArgumentNullException(nameof(transitionConfig));
            _input = input
                ?? throw new ArgumentNullException(nameof(input));
            _loading = loading
                ?? throw new ArgumentNullException(nameof(loading));
            _logging = logging
                ?.For<GameplayFlow>()
                ?? throw new ArgumentNullException(nameof(logging));

            _config.Validate();
        }

        public async UniTask StartGameplayAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            using (CancellationTokenSource operationSource =
                   CreateOperationSource(cancellationToken))
            {
                CancellationToken operationToken =
                    operationSource.Token;

                await _operationGate.WaitAsync(operationToken);

                try
                {
                    ThrowIfDisposed();

                    if (_isGameplayActive)
                    {
                        return;
                    }

                    using (IInputSuspensionHandle suspension =
                           _input.AcquireSuspension())
                    {
                        await StartGameplayCoreAsync(operationToken);
                    }
                }
                finally
                {
                    _operationGate.Release();
                }
            }
        }

        public async UniTask ReturnToMenuAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            using (CancellationTokenSource operationSource =
                   CreateOperationSource(cancellationToken))
            {
                CancellationToken operationToken =
                    operationSource.Token;

                await _operationGate.WaitAsync(operationToken);

                try
                {
                    ThrowIfDisposed();

                    if (!_isGameplayActive)
                    {
                        return;
                    }

                    using (IInputSuspensionHandle suspension =
                           _input.AcquireSuspension())
                    {
                        await ReturnToMenuCoreAsync(operationToken);
                    }
                }
                finally
                {
                    _operationGate.Release();
                }
            }
        }

        public void Attach(IGameplayView view)
        {
            ThrowIfDisposed();

            if (view == null)
            {
                throw new ArgumentNullException(nameof(view));
            }

            lock (_viewLock)
            {
                ThrowIfDisposed();

                if (_view != null && !ReferenceEquals(_view, view))
                {
                    throw new InvalidOperationException(
                        "A gameplay view is already attached.");
                }

                _view = view;
                _viewSource.TrySetResult(view);
            }
        }

        public void Detach(IGameplayView view)
        {
            if (_disposed || view == null)
            {
                return;
            }

            lock (_viewLock)
            {
                if (!ReferenceEquals(_view, view))
                {
                    return;
                }

                _view = null;
                _viewSource = CreateViewSource();
            }
        }

        private async UniTask StartGameplayCoreAsync(
            CancellationToken cancellationToken)
        {
            bool committed = false;
            IResourceHandle<GameObject> preloadHandle = null;
            IUnityResourceInstanceHandle instanceHandle = null;

            try
            {
                await EnterLoadingOwnerAsync(
                    _config.MenuScene.Id,
                    _config.EnterLoadingMessage,
                    cancellationToken);

                Progress<float> progress =
                    new Progress<float>(value =>
                        _loading.ReportProgress(
                            value * 0.65f,
                            _config.EnterLoadingMessage));

                if (!_scenes.IsLoaded(_config.GameplayScene.Id))
                {
                    SceneRequest request =
                        new SceneRequestBuilder(_config.GameplayScene.Id)
                            .WithProgress(progress)
                            .Build();

                    await _scenes.LoadAsync(request, cancellationToken);
                }

                if (!_scenes.IsInitialized(_config.GameplayScene.Id))
                {
                    await _scenes.PrepareAsync(
                        _config.GameplayScene.Id,
                        false,
                        cancellationToken);
                }

                IGameplayView view =
                    await WaitForViewAsync(cancellationToken);

                _loading.ReportProgress(
                    0.7f,
                    _config.EnterLoadingMessage);

                preloadHandle =
                    await _resources.LoadAsync<GameObject>(
                        _config.LevelAddress,
                        cancellationToken);

                _loading.ReportProgress(
                    0.85f,
                    _config.EnterLoadingMessage);

                instanceHandle =
                    await _unityResources.InstantiateHandleAsync(
                        _config.LevelAddress,
                        view.ContentRoot,
                        false,
                        cancellationToken);

                await _transitions.CoverAsync(
                    _transitionConfig.CoverDuration,
                    cancellationToken);

                await _scenes.SetAsActiveSceneAsync(
                    _config.GameplayScene.Id,
                    cancellationToken);

                committed = true;
                _isGameplayActive = true;
                _levelInstance = instanceHandle;
                instanceHandle = null;

                _loading.ReportProgress(
                    1f,
                    _config.EnterLoadingMessage);

                await UnloadIfLoadedAsync(
                    _config.MenuScene.Id,
                    CancellationToken.None);

                await UnloadIfLoadedAsync(
                    _config.NavigationLoadingScene.Id,
                    CancellationToken.None);

                await RevealOrRestoreImmediateAsync();
            }
            catch
            {
                instanceHandle?.Release();

                if (committed)
                {
                    await CleanupAfterCommittedStartAsync();
                }
                else
                {
                    await RestoreOwnerAsync(
                        _config.MenuScene.Id,
                        _config.GameplayScene.Id);
                }

                throw;
            }
            finally
            {
                preloadHandle?.Release();
            }
        }

        private async UniTask ReturnToMenuCoreAsync(
            CancellationToken cancellationToken)
        {
            bool committed = false;

            try
            {
                await EnterLoadingOwnerAsync(
                    _config.GameplayScene.Id,
                    _config.ReturnLoadingMessage,
                    cancellationToken);

                if (!_scenes.IsLoaded(_config.MenuScene.Id))
                {
                    SceneRequest request =
                        new SceneRequestBuilder(_config.MenuScene.Id)
                            .ActivateOnLoad()
                            .Build();

                    await _scenes.LoadAsync(request, cancellationToken);
                }
                else if (!_scenes.IsInitialized(_config.MenuScene.Id))
                {
                    await _scenes.PrepareAsync(
                        _config.MenuScene.Id,
                        false,
                        cancellationToken);
                }

                _loading.ReportProgress(
                    0.85f,
                    _config.ReturnLoadingMessage);

                await _transitions.CoverAsync(
                    _transitionConfig.CoverDuration,
                    cancellationToken);

                await _scenes.SetAsActiveSceneAsync(
                    _config.MenuScene.Id,
                    cancellationToken);

                committed = true;
                _isGameplayActive = false;
                ReleaseLevelInstance();

                _loading.ReportProgress(
                    1f,
                    _config.ReturnLoadingMessage);

                await UnloadIfLoadedAsync(
                    _config.GameplayScene.Id,
                    CancellationToken.None);

                await UnloadIfLoadedAsync(
                    _config.NavigationLoadingScene.Id,
                    CancellationToken.None);

                await RevealOrRestoreImmediateAsync();
            }
            catch
            {
                if (committed)
                {
                    _isGameplayActive = false;
                    ReleaseLevelInstance();
                    await CleanupAfterCommittedReturnAsync();
                }
                else
                {
                    await RestoreOwnerAsync(
                        _config.GameplayScene.Id,
                        _config.MenuScene.Id);
                }

                throw;
            }
        }

        private async UniTask EnterLoadingOwnerAsync(
            string previousSceneId,
            string message,
            CancellationToken cancellationToken)
        {
            _loading.ReportProgress(0f, message);

            if (!_scenes.IsLoaded(_config.NavigationLoadingScene.Id))
            {
                SceneRequest request =
                    new SceneRequestBuilder(
                        _config.NavigationLoadingScene.Id)
                        .ActivateOnLoad()
                        .Build();

                await _scenes.LoadAsync(request, cancellationToken);
            }
            else if (!_scenes.IsInitialized(
                         _config.NavigationLoadingScene.Id))
            {
                await _scenes.PrepareAsync(
                    _config.NavigationLoadingScene.Id,
                    false,
                    cancellationToken);
            }

            await _loading.WaitUntilReadyAsync(cancellationToken);

            await _transitions.CoverAsync(
                _transitionConfig.CoverDuration,
                cancellationToken);

            await _scenes.SetAsActiveSceneAsync(
                _config.NavigationLoadingScene.Id,
                cancellationToken);

            await _loading.ShowAsync(cancellationToken);

            if (!_scenes.IsLoaded(previousSceneId))
            {
                throw new InvalidOperationException(
                    $"Previous scene '{previousSceneId}' was released before " +
                    "the destination committed.");
            }

            await _transitions.RevealAsync(
                _transitionConfig.RevealDuration,
                cancellationToken);
        }

        private async UniTask RestoreOwnerAsync(
            string ownerSceneId,
            string failedSceneId)
        {
            CoverImmediateSafely();

            try
            {
                if (_scenes.IsLoaded(ownerSceneId) &&
                    _scenes.IsInitialized(ownerSceneId))
                {
                    await _scenes.SetAsActiveSceneAsync(
                        ownerSceneId,
                        CancellationToken.None);
                }
            }
            catch (Exception exception)
            {
                _logging.Error(
                    $"Restoring scene owner '{ownerSceneId}' failed.",
                    exception);
            }

            await UnloadSafelyAsync(failedSceneId);
            await UnloadSafelyAsync(
                _config.NavigationLoadingScene.Id);
            await RevealOrRestoreImmediateAsync();
        }

        private async UniTask CleanupAfterCommittedStartAsync()
        {
            await UnloadSafelyAsync(_config.MenuScene.Id);
            await UnloadSafelyAsync(
                _config.NavigationLoadingScene.Id);
            await RevealOrRestoreImmediateAsync();
        }

        private async UniTask CleanupAfterCommittedReturnAsync()
        {
            await UnloadSafelyAsync(_config.GameplayScene.Id);
            await UnloadSafelyAsync(
                _config.NavigationLoadingScene.Id);
            await RevealOrRestoreImmediateAsync();
        }

        private async UniTask RevealOrRestoreImmediateAsync()
        {
            try
            {
                await _transitions.RevealAsync(
                    _transitionConfig.RevealDuration,
                    CancellationToken.None);
            }
            catch (Exception exception)
            {
                _logging.Error(
                    "Transition reveal failed; restoring the revealed state immediately.",
                    exception);

                try
                {
                    _transitions.SetRevealedImmediate();
                }
                catch (Exception immediateException)
                {
                    _logging.Error(
                        "Restoring the revealed transition state failed.",
                        immediateException);
                }
            }
        }

        private void CoverImmediateSafely()
        {
            try
            {
                _transitions.SetCoveredImmediate();
            }
            catch (Exception exception)
            {
                _logging.Error(
                    "Restoring the covered transition state failed.",
                    exception);
            }
        }

        private async UniTask UnloadIfLoadedAsync(
            string sceneId,
            CancellationToken cancellationToken)
        {
            if (_scenes.IsLoaded(sceneId))
            {
                await _scenes.UnloadAsync(
                    sceneId,
                    cancellationToken);
            }
        }

        private async UniTask UnloadSafelyAsync(string sceneId)
        {
            try
            {
                await UnloadIfLoadedAsync(
                    sceneId,
                    CancellationToken.None);
            }
            catch (Exception exception)
            {
                _logging.Error(
                    $"Cleaning up scene '{sceneId}' failed.",
                    exception);
            }
        }

        private UniTask<IGameplayView> WaitForViewAsync(
            CancellationToken cancellationToken)
        {
            lock (_viewLock)
            {
                if (_view != null)
                {
                    return UniTask.FromResult(_view);
                }

                return _viewSource.Task.AttachExternalCancellation(
                    cancellationToken);
            }
        }

        private CancellationTokenSource CreateOperationSource(
            CancellationToken cancellationToken)
        {
            ThrowIfDisposed();

            return CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken,
                _shutdownSource.Token);
        }

        private static UniTaskCompletionSource<IGameplayView>
            CreateViewSource()
        {
            return new UniTaskCompletionSource<IGameplayView>();
        }

        private void ReleaseLevelInstance()
        {
            _levelInstance?.Release();
            _levelInstance = null;
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(GameplayFlow));
            }
        }

        public Task ShutdownAsync(
            CancellationToken cancellationToken = default)
        {
            Task shutdownTask;

            lock (_lifecycleLock)
            {
                ThrowIfDisposed();

                if (_shutdownTask == null ||
                    _shutdownTask.IsCanceled ||
                    _shutdownTask.IsFaulted)
                {
                    _shutdownTask = ShutdownOperationsAsync();
                }

                shutdownTask = _shutdownTask;
            }

            return AwaitWithCancellationAsync(
                shutdownTask,
                cancellationToken);
        }

        private async Task ShutdownOperationsAsync()
        {
            _shutdownSource.Cancel();

            await _operationGate.WaitAsync(CancellationToken.None);

            try
            {
                _isGameplayActive = false;
                ReleaseLevelInstance();
            }
            finally
            {
                _operationGate.Release();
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
            lock (_lifecycleLock)
            {
                if (_disposed)
                {
                    return;
                }

                if (_shutdownTask != null &&
                    !_shutdownTask.IsCompleted)
                {
                    throw new InvalidOperationException(
                        "Gameplay flow shutdown is still running. Await " +
                        "ShutdownAsync before disposing the flow.");
                }

                if (_shutdownTask == null &&
                    !_operationGate.Wait(0))
                {
                    throw new InvalidOperationException(
                        "Gameplay flow still owns an active operation. Await " +
                        "ShutdownAsync before disposing the flow.");
                }

                if (_shutdownTask == null)
                {
                    _operationGate.Release();
                }

                _disposed = true;
            }

            _shutdownSource.Cancel();
            ReleaseLevelInstance();
            _shutdownSource.Dispose();
        }
    }
}
