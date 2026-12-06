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
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Time;

namespace Game.Gameplay
{
    internal sealed partial class GameplayRouteContributor :
        IApplicationRouteContributor,
        IGameplayRouteHost
    {
        private readonly GameplayConfig _config;
        private readonly IUnityResourceService _unityResources;
        private readonly IServiceProvider _services;
        private readonly IGameplayModeSelector _modes;
        private readonly object _viewLock = new object();

        private UniTaskCompletionSource<GameplayRouteBinding> _bindingSource =
            CreateBindingSource();
        private GameplayRouteBinding _binding;

        public int Order => 0;

        public GameplayRouteContributor(
            GameplayConfig config,
            MissionModeConfig missionConfig,
            IUnityResourceService unityResources,
            IInputService input,
            IUnityLifecycle lifecycle,
            IGameClock gameClock,
            MissionSessionFactory missionSessions,
            ILogService logging = null,
            IServiceProvider services = null,
            IGameplayModeSelector modes = null)
        {
            _config = config
                ?? throw new ArgumentNullException(nameof(config));
            _unityResources = unityResources
                ?? throw new ArgumentNullException(nameof(unityResources));
            // The mission services stay explicit until the sample mode moves to its own feature.
            _services = new GameplayServices(services, config,
                missionConfig ?? throw new ArgumentNullException(nameof(missionConfig)), unityResources,
                input ?? throw new ArgumentNullException(nameof(input)),
                lifecycle ?? throw new ArgumentNullException(nameof(lifecycle)),
                gameClock ?? throw new ArgumentNullException(nameof(gameClock)),
                missionSessions ?? throw new ArgumentNullException(nameof(missionSessions)),
                logging);
            _modes = modes;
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
            return await OpenLevelAsync(binding, cancellationToken);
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
