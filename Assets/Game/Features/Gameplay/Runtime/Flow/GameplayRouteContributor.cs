using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Time;

namespace Game.Gameplay
{
    internal sealed class GameplayRouteContributor :
        IApplicationRouteContributor,
        IGameplayRouteHost
    {
        private readonly GameplayConfig _config;
        private readonly IResourceService _resources;
        private readonly IUnityResourceService _unityResources;
        private readonly IInputService _input;
        private readonly IUnityLifecycle _lifecycle;
        private readonly IGameClock _gameClock;
        private readonly MissionSessionFactory _missionSessions;
        private readonly object _viewLock = new object();

        private UniTaskCompletionSource<GameplayRouteBinding> _bindingSource =
            CreateBindingSource();
        private GameplayRouteBinding _binding;

        public int Order => 0;

        public GameplayRouteContributor(
            GameplayConfig config,
            IResourceService resources,
            IUnityResourceService unityResources,
            IInputService input,
            IUnityLifecycle lifecycle,
            IGameClock gameClock,
            MissionSessionFactory missionSessions)
        {
            _config = config
                ?? throw new ArgumentNullException(nameof(config));
            _resources = resources
                ?? throw new ArgumentNullException(nameof(resources));
            _unityResources = unityResources
                ?? throw new ArgumentNullException(nameof(unityResources));
            _input = input
                ?? throw new ArgumentNullException(nameof(input));
            _lifecycle = lifecycle
                ?? throw new ArgumentNullException(nameof(lifecycle));
            _gameClock = gameClock
                ?? throw new ArgumentNullException(nameof(gameClock));
            _missionSessions = missionSessions
                ?? throw new ArgumentNullException(nameof(missionSessions));

            _config.Validate();
        }

        public bool AppliesTo(ApplicationRoute route)
        {
            return ReferenceEquals(route, _config.Route);
        }

        public async UniTask<IApplicationRouteLease> PrepareAsync(
            ApplicationRoute route,
            CancellationToken cancellationToken = default)
        {
            if (route == null)
            {
                throw new ArgumentNullException(nameof(route));
            }

            if (!AppliesTo(route))
            {
                throw new InvalidOperationException(
                    $"Gameplay contributor does not apply to route " +
                    $"'{route.Id}'.");
            }

            GameplayRouteBinding binding =
                await WaitForBindingAsync(cancellationToken);
            IResourceHandle<GameObject> preloadHandle = null;
            IUnityResourceInstanceHandle levelHandle = null;
            IUnityResourceInstanceHandle playerHandle = null;
            GameplayInputReader inputReader = null;
            GameplayPlayerMotor playerMotor = null;
            MissionSession missionSession = null;

            try
            {
                preloadHandle =
                    await _resources.LoadAsync<GameObject>(
                        _config.LevelAddress,
                        cancellationToken);

                levelHandle =
                    await _unityResources.InstantiateHandleAsync(
                        _config.LevelAddress,
                        binding.SceneContext.LevelRoot,
                        false,
                        cancellationToken);

                playerHandle =
                    await _unityResources.InstantiateHandleAsync(
                        _config.PlayerAddress,
                        binding.SceneContext.PlayerRoot,
                        false,
                        cancellationToken);

                playerMotor = playerHandle.Instance
                    .GetComponent<GameplayPlayerMotor>();

                if (playerMotor == null)
                {
                    throw new InvalidOperationException(
                        $"Gameplay player '{_config.PlayerAddress}' requires " +
                        $"{nameof(GameplayPlayerMotor)}.");
                }

                inputReader = new GameplayInputReader(
                    _input,
                    _config.GameplayInputMapId,
                    _config.MoveActionId);
                playerMotor.Initialize(
                    inputReader,
                    _lifecycle,
                    _gameClock,
                    binding.SceneContext.MovementBounds,
                    _config.PlayerSpeed);
                playerMotor.ResetPosition();

                missionSession = await _missionSessions.CreateAsync(
                    binding.SceneContext,
                    playerMotor,
                    inputReader,
                    cancellationToken);
                await missionSession.StartAsync(cancellationToken);
                _missionSessions.SetActive(missionSession);

                GameplayRouteLease lease =
                    new GameplayRouteLease(
                        levelHandle,
                        playerHandle,
                        inputReader,
                        playerMotor,
                        missionSession,
                        _missionSessions);
                levelHandle = null;
                playerHandle = null;
                inputReader = null;
                playerMotor = null;
                missionSession = null;
                return lease;
            }
            catch
            {
                if (missionSession != null)
                {
                    _missionSessions.ClearActive(missionSession);
                    await missionSession.StopAsync();
                }

                playerMotor?.Dispose();
                inputReader?.Dispose();
                playerHandle?.Release();
                levelHandle?.Release();
                throw;
            }
            finally
            {
                preloadHandle?.Release();
            }
        }

        public void Attach(
            IGameplayView view,
            GameplaySceneContext sceneContext)
        {
            if (view == null)
            {
                throw new ArgumentNullException(nameof(view));
            }

            if (sceneContext == null)
            {
                throw new ArgumentNullException(nameof(sceneContext));
            }

            GameplayRouteBinding binding =
                new GameplayRouteBinding(view, sceneContext);

            lock (_viewLock)
            {
                if (_binding != null &&
                    (!_binding.Matches(view, sceneContext)))
                {
                    throw new InvalidOperationException(
                        "A gameplay route binding is already attached.");
                }

                _binding = binding;
                _bindingSource.TrySetResult(binding);
            }
        }

        public void Detach(
            IGameplayView view,
            GameplaySceneContext sceneContext)
        {
            if (view == null)
            {
                return;
            }

            lock (_viewLock)
            {
                if (_binding == null ||
                    !_binding.Matches(view, sceneContext))
                {
                    return;
                }

                _binding = null;
                _bindingSource = CreateBindingSource();
            }
        }

        private UniTask<GameplayRouteBinding> WaitForBindingAsync(
            CancellationToken cancellationToken)
        {
            lock (_viewLock)
            {
                if (_binding != null)
                {
                    return UniTask.FromResult(_binding);
                }

                return _bindingSource.Task.AttachExternalCancellation(
                    cancellationToken);
            }
        }

        private static UniTaskCompletionSource<GameplayRouteBinding>
            CreateBindingSource()
        {
            return new UniTaskCompletionSource<GameplayRouteBinding>();
        }

        private sealed class GameplayRouteBinding
        {
            public IGameplayView View { get; }
            public GameplaySceneContext SceneContext { get; }

            public GameplayRouteBinding(
                IGameplayView view,
                GameplaySceneContext sceneContext)
            {
                View = view ?? throw new ArgumentNullException(nameof(view));
                SceneContext = sceneContext
                    ?? throw new ArgumentNullException(nameof(sceneContext));
            }

            public bool Matches(
                IGameplayView view,
                GameplaySceneContext sceneContext)
            {
                return ReferenceEquals(View, view) &&
                       ReferenceEquals(SceneContext, sceneContext);
            }
        }

        private sealed class GameplayRouteLease :
            IApplicationRouteLease
        {
            private IUnityResourceInstanceHandle _level;
            private IUnityResourceInstanceHandle _player;
            private GameplayInputReader _inputReader;
            private GameplayPlayerMotor _playerMotor;
            private MissionSession _missionSession;
            private MissionSessionFactory _missionSessions;

            public GameplayRouteLease(
                IUnityResourceInstanceHandle level,
                IUnityResourceInstanceHandle player,
                GameplayInputReader inputReader,
                GameplayPlayerMotor playerMotor,
                MissionSession missionSession,
                MissionSessionFactory missionSessions)
            {
                _level = level
                    ?? throw new ArgumentNullException(nameof(level));
                _player = player
                    ?? throw new ArgumentNullException(nameof(player));
                _inputReader = inputReader
                    ?? throw new ArgumentNullException(nameof(inputReader));
                _playerMotor = playerMotor
                    ?? throw new ArgumentNullException(nameof(playerMotor));
                _missionSession = missionSession
                    ?? throw new ArgumentNullException(nameof(missionSession));
                _missionSessions = missionSessions
                    ?? throw new ArgumentNullException(nameof(missionSessions));
            }

            public async UniTask ReleaseAsync(
                CancellationToken cancellationToken = default)
            {
                if (_missionSession != null)
                {
                    _missionSessions.ClearActive(_missionSession);
                    await _missionSession.StopAsync();
                    _missionSession = null;
                }

                _missionSessions = null;

                _playerMotor?.Dispose();
                _playerMotor = null;
                _inputReader?.Dispose();
                _inputReader = null;
                _player?.Release();
                _player = null;
                _level?.Release();
                _level = null;
            }
        }
    }
}
