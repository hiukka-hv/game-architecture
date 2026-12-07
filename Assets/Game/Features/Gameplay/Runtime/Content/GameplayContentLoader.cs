using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Pooling;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Scheduling;
using UnityArchitect.Systems.Threading;
using UnityArchitect.Systems.Time;

namespace Game.Gameplay
{
    /// <summary>
    /// Loads <see cref="GameplayContent"/> before the gameplay scene, checks it, builds the services that depend on it
    /// and serves both until its lease is released after the scene unloads. This is the pattern for route-only data:
    /// keep it out of boot installers, load it here and register scene services that read it from
    /// <see cref="IGameplayContent"/>. One load at a time; main thread only.
    /// </summary>
    internal sealed class GameplayContentLoader :
        IApplicationRouteContentLoader,
        IGameplayContent,
        IServiceProvider
    {
        private readonly GameplayConfig _config;
        private readonly IServiceProvider _application;
        private object[] _provided;

        public GameplayContentLoader(GameplayConfig config, IServiceProvider application)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _application = application ?? throw new ArgumentNullException(nameof(application));
        }

        public int Order => 0;

        public bool IsLoaded => _provided != null;

        public GameplayContent Content => Require<GameplayContent>();

        public bool AppliesTo(ApplicationRoute route) => ReferenceEquals(route, _config.Route);

        public async UniTask<IApplicationRouteLease> LoadContentAsync(
            ApplicationRoute route, CancellationToken cancellationToken = default)
        {
            if (IsLoaded)
            {
                throw new InvalidOperationException("Gameplay content is already loaded.");
            }

            IResourceHandle<GameplayContent> handle = await Resolve<IResourceService>()
                .LoadAsync<GameplayContent>(_config.ContentAddress, cancellationToken);
            try
            {
                _provided = Build(handle.Value);
            }
            catch
            {
                handle.Release();
                throw;
            }

            return new ContentLease(this, handle);
        }

        public T Require<T>() where T : class
        {
            if (!IsLoaded)
            {
                throw new InvalidOperationException(
                    $"{typeof(T).Name} is gameplay content and is only available while the gameplay route is open.");
            }

            return GetService(typeof(T)) as T ?? throw new InvalidOperationException(
                $"Gameplay content provides no {typeof(T).Name}.");
        }

        public object GetService(Type serviceType)
        {
            foreach (object provided in _provided ?? Array.Empty<object>())
            {
                if (serviceType.IsInstanceOfType(provided))
                {
                    return provided;
                }
            }

            return null;
        }

        // Everything the route serves from its content; checked before anything is exposed.
        private object[] Build(GameplayContent content)
        {
            if (content == null)
            {
                throw new InvalidOperationException($"No gameplay content at '{_config.ContentAddress}'.");
            }

            content.Validate();
            MissionModeConfig mission = content.Mission;
            Resolve<IInputService>().GetMap(mission.InputMapId)
                .GetValueAction<System.Numerics.Vector2>(mission.MoveActionId);
            var sessions = new MissionSessionFactory(
                mission.MissionConfig,
                mission.MissionSnapshotChannel,
                Resolve<IUnityGameObjectPoolService>(),
                Resolve<IUnityLifecycle>(),
                Resolve<IScheduler>(),
                Resolve<IGameClock>(),
                Resolve<IMainThreadDispatcher>());
            return new object[] { content, mission, mission.MissionConfig, mission.MissionSnapshotChannel, sessions };
        }

        private T Resolve<T>() where T : class =>
            _application.GetService(typeof(T)) as T
            ?? throw new InvalidOperationException($"Gameplay content needs the {typeof(T).Name} service.");

        private sealed class ContentLease : IApplicationRouteLease
        {
            private GameplayContentLoader _owner;
            private IResourceHandle _handle;

            public ContentLease(GameplayContentLoader owner, IResourceHandle handle)
            {
                _owner = owner;
                _handle = handle;
            }

            public UniTask ReleaseAsync(CancellationToken cancellationToken = default)
            {
                if (_owner != null)
                {
                    _owner._provided = null;
                    _owner = null;
                    _handle.Release();
                    _handle = null;
                }

                return UniTask.CompletedTask;
            }
        }
    }
}
