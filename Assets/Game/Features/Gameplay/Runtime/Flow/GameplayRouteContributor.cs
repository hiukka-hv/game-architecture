using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using UnityEngine;
using UnityArchitect.Core.Application;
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
                CheckPreparation(binding, cancellationToken);
                preloadHandle =
                    await _resources.LoadAsync<GameObject>(
                        _config.LevelAddress,
                        cancellationToken);

                CheckPreparation(binding, cancellationToken);
                levelHandle =
                    await _unityResources.InstantiateHandleAsync(
                        _config.LevelAddress,
                        binding.SceneContext.LevelRoot,
                        false,
                        cancellationToken);

                CheckPreparation(binding, cancellationToken);
                playerHandle =
                    await _unityResources.InstantiateHandleAsync(
                        _config.PlayerAddress,
                        binding.SceneContext.PlayerRoot,
                        false,
                        cancellationToken);

                CheckPreparation(binding, cancellationToken);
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
                CheckPreparation(binding, cancellationToken);
                await missionSession.StartAsync(cancellationToken);
                CheckPreparation(binding, cancellationToken);
                _missionSessions.SetActive(missionSession);

                IResourceHandle<GameObject> completedPreload = preloadHandle;
                preloadHandle = null;
                completedPreload.Release();
                CheckPreparation(binding, cancellationToken);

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
            catch (Exception preparationException)
            {
                List<Exception> failures = await ReleaseOwnedContentAsync(
                    _missionSessions,
                    missionSession,
                    playerMotor,
                    inputReader,
                    playerHandle,
                    levelHandle,
                    preloadHandle);
                if (failures.Count > 0)
                {
                    failures.Insert(0, preparationException);
                    throw new AggregateException(
                        "Gameplay preparation and cleanup failed.",
                        failures);
                }
                throw;
            }
        }

        private void CheckPreparation(GameplayRouteBinding binding, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            lock (_viewLock)
            {
                if (!ReferenceEquals(_binding, binding))
                {
                    throw new InvalidOperationException("The gameplay scene binding changed during preparation.");
                }
            }

            if (binding.SceneContext == null)
            {
                throw new InvalidOperationException("The gameplay scene context was destroyed during preparation.");
            }
            binding.SceneContext.ValidateConfiguration();
        }

        private static async UniTask<List<Exception>> ReleaseOwnedContentAsync(
            MissionSessionFactory missionSessions,
            MissionSession missionSession,
            GameplayPlayerMotor playerMotor,
            GameplayInputReader inputReader,
            IUnityResourceInstanceHandle playerHandle,
            IUnityResourceInstanceHandle levelHandle,
            IResourceHandle<GameObject> preloadHandle)
        {
            List<Exception> failures = new List<Exception>();
            if (missionSession != null)
            {
                TryRelease(() => missionSessions.ClearActive(missionSession), failures);
                try
                {
                    await missionSession.StopAsync();
                }
                catch (Exception exception)
                {
                    failures.Add(exception);
                }
            }

            TryRelease(() => playerMotor?.Dispose(), failures);
            TryRelease(() => inputReader?.Dispose(), failures);
            TryRelease(() => playerHandle?.Release(), failures);
            TryRelease(() => levelHandle?.Release(), failures);
            TryRelease(() => preloadHandle?.Release(), failures);
            return failures;
        }

        private static void TryRelease(Action action, List<Exception> failures)
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failures.Add(exception);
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
                if (_binding != null)
                {
                    if (!_binding.Matches(view, sceneContext))
                    {
                        throw new InvalidOperationException("A gameplay route binding is already attached.");
                    }
                    return;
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
            IApplicationRouteLease,
            IShutdownCleanupState
        {
            private readonly object _releaseLock = new object();
            private readonly List<Exception> _terminalFailures =
                new List<Exception>();
            private IUnityResourceInstanceHandle _level;
            private IUnityResourceInstanceHandle _player;
            private GameplayInputReader _inputReader;
            private GameplayPlayerMotor _playerMotor;
            private MissionSession _missionSession;
            private MissionSessionFactory _missionSessions;
            private Task _releaseTask;
            private bool _hasPendingCleanup;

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

            public bool HasPendingCleanup =>
                Volatile.Read(ref _hasPendingCleanup);

            public UniTask ReleaseAsync(
                CancellationToken cancellationToken = default)
            {
                // Cleanup owns completion; a caller cannot cancel resource release.
                // A completed attempt is restarted only for retained retry-safe handles.
                TaskCompletionSource<bool> completion;
                lock (_releaseLock)
                {
                    if (_releaseTask != null && (!_releaseTask.IsCompleted || !HasPendingCleanup))
                    {
                        return _releaseTask.AsUniTask();
                    }

                    completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _releaseTask = completion.Task;
                }

                _ = CompleteReleaseAsync(completion);
                return completion.Task.AsUniTask();
            }

            private async Task CompleteReleaseAsync(TaskCompletionSource<bool> completion)
            {
                try
                {
                    await ReleaseCoreAsync();
                    completion.TrySetResult(true);
                }
                catch (Exception exception)
                {
                    completion.TrySetException(exception);
                }
            }

            private async Task ReleaseCoreAsync()
            {
                // Mission, motor and input cleanup are single-attempt owners.
                // Their failures are terminal and stay reportable after a retry.
                if (_missionSessions != null)
                {
                    MissionSessionFactory missionSessions = _missionSessions;
                    MissionSession missionSession = _missionSession;
                    GameplayPlayerMotor playerMotor = _playerMotor;
                    GameplayInputReader inputReader = _inputReader;
                    _missionSessions = null;
                    _missionSession = null;
                    _playerMotor = null;
                    _inputReader = null;

                    _terminalFailures.AddRange(
                        await ReleaseOwnedContentAsync(
                            missionSessions,
                            missionSession,
                            playerMotor,
                            inputReader,
                            null,
                            null,
                            null));
                }

                // Reverse release stops at a pending handle and conservatively retains
                // earlier content, matching the application shutdown barrier.
                Exception pendingFailure = null;
                if (TryReleaseInstance(_player, out pendingFailure))
                {
                    _player = null;
                    if (TryReleaseInstance(_level, out pendingFailure))
                    {
                        _level = null;
                    }
                }

                Volatile.Write(ref _hasPendingCleanup, pendingFailure != null);
                if (pendingFailure != null)
                {
                    List<Exception> failures =
                        new List<Exception>(_terminalFailures);
                    failures.Add(pendingFailure);
                    throw new AggregateException(
                        "Gameplay content cleanup remains pending.",
                        failures);
                }

                if (_terminalFailures.Count > 0)
                {
                    throw new AggregateException(
                        "Gameplay content cleanup failed.",
                        _terminalFailures);
                }
            }

            private bool TryReleaseInstance(
                IUnityResourceInstanceHandle handle,
                out Exception pendingFailure)
            {
                pendingFailure = null;
                if (handle == null)
                {
                    return true;
                }

                try
                {
                    handle.Release();
                }
                catch (Exception exception)
                {
                    if (!handle.IsReleased)
                    {
                        pendingFailure = exception;
                        return false;
                    }

                    _terminalFailures.Add(exception);
                    return true;
                }

                if (!handle.IsReleased)
                {
                    pendingFailure = new InvalidOperationException(
                        $"Gameplay resource instance '{handle.Key}' still owns cleanup.");
                    return false;
                }

                return true;
            }
        }
    }
}
