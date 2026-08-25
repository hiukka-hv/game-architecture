using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Systems.Resource;

namespace Game.Gameplay
{
    internal sealed class GameplayRouteContributor :
        IApplicationRouteContributor,
        IGameplayRouteHost
    {
        private readonly GameplayConfig _config;
        private readonly IResourceService _resources;
        private readonly IUnityResourceService _unityResources;
        private readonly object _viewLock = new object();

        private UniTaskCompletionSource<IGameplayView> _viewSource =
            CreateViewSource();
        private IGameplayView _view;

        public int Order => 0;

        public GameplayRouteContributor(
            GameplayConfig config,
            IResourceService resources,
            IUnityResourceService unityResources)
        {
            _config = config
                ?? throw new ArgumentNullException(nameof(config));
            _resources = resources
                ?? throw new ArgumentNullException(nameof(resources));
            _unityResources = unityResources
                ?? throw new ArgumentNullException(nameof(unityResources));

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

            IGameplayView view =
                await WaitForViewAsync(cancellationToken);
            IResourceHandle<GameObject> preloadHandle = null;
            IUnityResourceInstanceHandle instanceHandle = null;

            try
            {
                preloadHandle =
                    await _resources.LoadAsync<GameObject>(
                        _config.LevelAddress,
                        cancellationToken);

                instanceHandle =
                    await _unityResources.InstantiateHandleAsync(
                        _config.LevelAddress,
                        view.ContentRoot,
                        false,
                        cancellationToken);

                GameplayRouteLease lease =
                    new GameplayRouteLease(instanceHandle);
                instanceHandle = null;
                return lease;
            }
            catch
            {
                instanceHandle?.Release();
                throw;
            }
            finally
            {
                preloadHandle?.Release();
            }
        }

        public void Attach(IGameplayView view)
        {
            if (view == null)
            {
                throw new ArgumentNullException(nameof(view));
            }

            lock (_viewLock)
            {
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
            if (view == null)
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

        private static UniTaskCompletionSource<IGameplayView>
            CreateViewSource()
        {
            return new UniTaskCompletionSource<IGameplayView>();
        }

        private sealed class GameplayRouteLease :
            IApplicationRouteLease
        {
            private IUnityResourceInstanceHandle _instance;

            public GameplayRouteLease(
                IUnityResourceInstanceHandle instance)
            {
                _instance = instance
                    ?? throw new ArgumentNullException(nameof(instance));
            }

            public UniTask ReleaseAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                _instance?.Release();
                _instance = null;
                return UniTask.CompletedTask;
            }
        }
    }
}
