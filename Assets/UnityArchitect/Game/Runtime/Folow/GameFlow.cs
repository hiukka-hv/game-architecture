using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Loading;
using Game.Splash;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Scene;
using UnityArchitect.Systems.Startup;

namespace Game.Flow
{
    internal sealed class GameFlow :
        IGameFlow,
        IDisposable
    {
        private enum FlowStage
        {
            EnterSplash,
            RunSplashAndCoreStartup,
            EnterLoading,
            InitializeGameAndPrepareMenu,
            EnterMenu,
            Completed
        }

        private readonly GameFlowConfig _flowConfig;
        private readonly TransitionConfig _transitionConfig;

        private readonly ISceneService _sceneService;
        private readonly ITransitionService _transitionService;

        private readonly ICoreStartupService _coreStartupService;
        private readonly IGameStartupService _gameStartupService;

        private readonly ISplashFlow _splashFlow;
        private readonly ILoadingFlow _loadingFlow;

        private readonly CancellationTokenSource _shutdownSource;

        private FlowStage _nextStage;
        private int _isRunning;
        private int _disposed;

        public GameFlow(
            GameFlowConfig flowConfig,
            TransitionConfig transitionConfig,
            ISceneService sceneService,
            ITransitionService transitionService,
            ICoreStartupService coreStartupService,
            IGameStartupService gameStartupService,
            ISplashFlow splashFlow,
            ILoadingFlow loadingFlow)
        {
            _flowConfig = flowConfig
                ?? throw new ArgumentNullException(
                    nameof(flowConfig));

            _transitionConfig = transitionConfig
                ?? throw new ArgumentNullException(
                    nameof(transitionConfig));

            _sceneService = sceneService
                ?? throw new ArgumentNullException(
                    nameof(sceneService));

            _transitionService = transitionService
                ?? throw new ArgumentNullException(
                    nameof(transitionService));

            _coreStartupService = coreStartupService
                ?? throw new ArgumentNullException(
                    nameof(coreStartupService));

            _gameStartupService = gameStartupService
                ?? throw new ArgumentNullException(
                    nameof(gameStartupService));

            _splashFlow = splashFlow
                ?? throw new ArgumentNullException(
                    nameof(splashFlow));

            _loadingFlow = loadingFlow
                ?? throw new ArgumentNullException(
                    nameof(loadingFlow));

            _flowConfig.Validate();
            _transitionConfig.Validate();

            _shutdownSource =
                new CancellationTokenSource();
        }

        public async UniTask RunAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            if (_nextStage == FlowStage.Completed)
            {
                return;
            }

            if (Interlocked.CompareExchange(
                    ref _isRunning,
                    1,
                    0) != 0)
            {
                throw new InvalidOperationException(
                    "Game flow is already running.");
            }

            try
            {
                using (CancellationTokenSource operationSource =
                       CancellationTokenSource.CreateLinkedTokenSource(
                           cancellationToken,
                           _shutdownSource.Token))
                {
                    await RunRemainingStagesAsync(
                        operationSource.Token);
                }
            }
            finally
            {
                Volatile.Write(
                    ref _isRunning,
                    0);
            }
        }

        private async UniTask RunRemainingStagesAsync(
            CancellationToken cancellationToken)
        {
            while (_nextStage != FlowStage.Completed)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ThrowIfDisposed();

                switch (_nextStage)
                {
                    case FlowStage.EnterSplash:
                        await EnterSplashAsync(cancellationToken);
                        _nextStage = FlowStage.RunSplashAndCoreStartup;
                        break;

                    case FlowStage.RunSplashAndCoreStartup:
                        await RunSplashAndCoreStartupAsync(cancellationToken);
                        _nextStage = FlowStage.EnterLoading;
                        break;

                    case FlowStage.EnterLoading:
                        await EnterLoadingAsync(cancellationToken);
                        _nextStage = FlowStage.InitializeGameAndPrepareMenu;
                        break;

                    case FlowStage.InitializeGameAndPrepareMenu:
                        await _loadingFlow.RunAsync(
                            InitializeGameAndPrepareMenuAsync,
                            cancellationToken);
                        _nextStage = FlowStage.EnterMenu;
                        break;

                    case FlowStage.EnterMenu:
                        await EnterMenuAsync(cancellationToken);
                        _nextStage = FlowStage.Completed;
                        break;

                    default:
                        throw new InvalidOperationException(
                            $"Unsupported game flow stage '{_nextStage}'.");
                }
            }
        }

        private async UniTask EnterSplashAsync(
            CancellationToken cancellationToken)
        {
            if (!_sceneService.IsLoaded(
                    _flowConfig.SplashSceneId))
            {
                SceneRequest request =
                    new SceneRequestBuilder(
                            _flowConfig.SplashSceneId)
                        .ActivateOnLoad()
                        .SetActiveScene()
                        .Build();

                await _sceneService
                    .LoadAsync(
                        request,
                        cancellationToken)
                    .AsUniTask();

                return;
            }

            await _sceneService
                .PrepareAsync(
                    _flowConfig.SplashSceneId,
                    true,
                    cancellationToken)
                .AsUniTask();
        }

        private UniTask RunSplashAndCoreStartupAsync(
            CancellationToken cancellationToken)
        {
            UniTask splashEnterTask =
                _splashFlow.PlayEnterAsync(
                    cancellationToken);

            UniTask coreStartupTask =
                _coreStartupService
                    .InitializeAsync(
                        cancellationToken)
                    .AsUniTask();

            return UniTask.WhenAll(
                splashEnterTask,
                coreStartupTask);
        }

        private async UniTask EnterLoadingAsync(
            CancellationToken cancellationToken)
        {
            await LoadLoadingSceneAsync(
                cancellationToken);

            await _sceneService
                .PrepareAsync(
                    _flowConfig.LoadingSceneId,
                    true,
                    cancellationToken)
                .AsUniTask();

            await _loadingFlow.WaitUntilReadyAsync(
                cancellationToken);

            await UniTask.NextFrame(
                cancellationToken);

            await UniTask.WhenAll(
                _splashFlow.PlayExitAsync(
                    cancellationToken),
                _loadingFlow.ShowAsync(
                    cancellationToken));

            await UniTask.NextFrame(
                cancellationToken);

            if (_sceneService.IsLoaded(
                    _flowConfig.SplashSceneId))
            {
                await _sceneService
                    .UnloadAsync(
                        _flowConfig.SplashSceneId,
                        cancellationToken)
                    .AsUniTask();
            }
        }

        private async UniTask LoadLoadingSceneAsync(
            CancellationToken cancellationToken)
        {
            if (_sceneService.IsLoaded(
                    _flowConfig.LoadingSceneId))
            {
                return;
            }

            SceneRequest request =
                new SceneRequestBuilder(
                        _flowConfig.LoadingSceneId)
                    .Build();

            await _sceneService
                .LoadAsync(
                    request,
                    cancellationToken)
                .AsUniTask();
        }

        private UniTask InitializeGameAndPrepareMenuAsync(
            CancellationToken cancellationToken)
        {
            UniTask gameStartupTask =
                _gameStartupService
                    .InitializeAsync(
                        cancellationToken)
                    .AsUniTask();

            UniTask prepareMenuTask =
                PrepareMenuAsync(
                    cancellationToken);

            return UniTask.WhenAll(
                gameStartupTask,
                prepareMenuTask);
        }

        private async UniTask PrepareMenuAsync(
            CancellationToken cancellationToken)
        {
            if (_sceneService.IsLoaded(
                    _flowConfig.MenuSceneId))
            {
                return;
            }

            SceneRequest request =
                new SceneRequestBuilder(
                        _flowConfig.MenuSceneId)
                    .Build();

            await _sceneService
                .LoadAsync(
                    request,
                    cancellationToken)
                .AsUniTask();
        }

        private async UniTask EnterMenuAsync(
            CancellationToken cancellationToken)
        {
            await _transitionService.CoverAsync(
                _transitionConfig.CoverDuration,
                cancellationToken);

            await _sceneService
                .PrepareAsync(
                    _flowConfig.MenuSceneId,
                    true,
                    cancellationToken)
                .AsUniTask();

            if (_sceneService.IsLoaded(
                    _flowConfig.LoadingSceneId))
            {
                await _sceneService
                    .UnloadAsync(
                        _flowConfig.LoadingSceneId,
                        cancellationToken)
                    .AsUniTask();
            }

            await _transitionService.RevealAsync(
                _transitionConfig.RevealDuration,
                cancellationToken);
        }

        private void ThrowIfDisposed()
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                throw new ObjectDisposedException(
                    nameof(GameFlow));
            }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(
                    ref _disposed,
                    1) != 0)
            {
                return;
            }

            _shutdownSource.Cancel();
        }
    }
}
