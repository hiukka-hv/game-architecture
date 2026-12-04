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
    internal sealed partial class GameplayRouteContributor :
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
                throw new InvalidOperationException($"Gameplay contributor does not apply to route '{route.Id}'.");
            }

            GameplayRouteBinding binding = await WaitForBindingAsync(cancellationToken);
            var owned = new OwnedContent();

            try
            {
                await BuildContentAsync(binding, owned, cancellationToken);
                return owned.CreateLease(_missionSessions);
            }
            catch (Exception preparationException)
            {
                List<Exception> failures = await owned.ReleaseAsync(_missionSessions);

                if (failures.Count > 0)
                {
                    failures.Insert(0, preparationException);
                    throw new AggregateException("Gameplay preparation and cleanup failed.", failures);
                }

                throw;
            }
        }

        /// <summary>
        /// Loads the level and player, wires input and the mission, and starts it. Every acquired resource is
        /// recorded on <paramref name="owned"/> immediately so a failure at any step can release it.
        /// </summary>
        private async UniTask BuildContentAsync(
            GameplayRouteBinding binding,
            OwnedContent owned,
            CancellationToken cancellationToken)
        {
            CheckPreparation(binding, cancellationToken);
            owned.PreloadHandle = await _resources.LoadAsync<GameObject>(_config.LevelAddress, cancellationToken);

            CheckPreparation(binding, cancellationToken);
            owned.LevelHandle = await _unityResources.InstantiateHandleAsync(
                _config.LevelAddress,
                binding.SceneContext.LevelRoot,
                false,
                cancellationToken);

            CheckPreparation(binding, cancellationToken);
            owned.PlayerHandle = await _unityResources.InstantiateHandleAsync(
                _config.PlayerAddress,
                binding.SceneContext.PlayerRoot,
                false,
                cancellationToken);

            CheckPreparation(binding, cancellationToken);
            InitializePlayer(binding, owned);

            owned.MissionSession = await _missionSessions.CreateAsync(
                binding.SceneContext,
                owned.PlayerMotor,
                owned.InputReader,
                cancellationToken);
            CheckPreparation(binding, cancellationToken);
            await owned.MissionSession.StartAsync(cancellationToken);
            CheckPreparation(binding, cancellationToken);
            _missionSessions.SetActive(owned.MissionSession);

            owned.ReleasePreload();
            CheckPreparation(binding, cancellationToken);
        }

        private void InitializePlayer(GameplayRouteBinding binding, OwnedContent owned)
        {
            GameplayPlayerMotor playerMotor = owned.PlayerHandle.Instance.GetComponent<GameplayPlayerMotor>();

            if (playerMotor == null)
            {
                throw new InvalidOperationException(
                    $"Gameplay player '{_config.PlayerAddress}' requires {nameof(GameplayPlayerMotor)}.");
            }

            owned.PlayerMotor = playerMotor;
            owned.InputReader = new GameplayInputReader(_input, _config.GameplayInputMapId, _config.MoveActionId);
            playerMotor.Initialize(
                owned.InputReader,
                _lifecycle,
                _gameClock,
                binding.SceneContext.MovementBounds,
                _config.PlayerSpeed);
            playerMotor.ResetPosition();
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


    }
}
