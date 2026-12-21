using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using UnityArchitect.Systems.Resource;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// Base for a mode feature's gameplay route content: loads one Addressable asset before the gameplay scene,
    /// builds what depends on it (configs it references, services that need them) and serves them until its lease is
    /// released after the scene unloads. Register a subclass as an app singleton and as an
    /// <see cref="IApplicationRouteContentLoader"/>; feature code reads its content with <see cref="Require{T}"/>.
    /// One load at a time; main thread only.
    /// </summary>
    public abstract class GameplayRouteContentLoader<TContent> :
        IApplicationRouteContentLoader,
        IServiceProvider
        where TContent : ScriptableObject
    {
        private readonly GameplayConfig _gameplay;
        private readonly IServiceProvider _application;
        private object[] _provided;

        protected GameplayRouteContentLoader(GameplayConfig gameplay, IServiceProvider application)
        {
            _gameplay = gameplay ?? throw new ArgumentNullException(nameof(gameplay));
            _application = application ?? throw new ArgumentNullException(nameof(application));
        }

        public virtual int Order => 0;

        public bool IsLoaded => _provided != null;

        /// <summary>The Addressables address of the content asset.</summary>
        protected abstract string Address { get; }

        public bool AppliesTo(ApplicationRoute route) => route != null && route.Id == _gameplay.Route.Id;

        public async UniTask<IApplicationRouteLease> LoadContentAsync(
            ApplicationRoute route, CancellationToken cancellationToken = default)
        {
            if (IsLoaded)
            {
                throw new InvalidOperationException($"{GetType().Name} content is already loaded.");
            }

            IResourceHandle<TContent> handle = await Resolve<IResourceService>()
                .LoadAsync<TContent>(Address, cancellationToken);
            try
            {
                TContent content = handle.Value ?? throw new InvalidOperationException(
                    $"No {typeof(TContent).Name} at '{Address}'.");
                _provided = Build(content) ?? throw new InvalidOperationException($"{GetType().Name} built nothing.");
            }
            catch
            {
                handle.Release();
                throw;
            }

            return new ContentLease(this, handle);
        }

        /// <summary>Returns a piece of the loaded content by type; throws outside the gameplay route.</summary>
        public T Require<T>() where T : class
        {
            if (!IsLoaded)
            {
                throw new InvalidOperationException(
                    $"{typeof(T).Name} is gameplay route content and is only available while gameplay is open.");
            }

            return GetService(typeof(T)) as T ?? throw new InvalidOperationException(
                $"{GetType().Name} provides no {typeof(T).Name}.");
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

        /// <summary>
        /// Checks the loaded asset and returns everything this loader serves; throw to reject it. Nothing is
        /// exposed until it returns.
        /// </summary>
        protected abstract object[] Build(TContent content);

        protected T Resolve<T>() where T : class =>
            _application.GetService(typeof(T)) as T
            ?? throw new InvalidOperationException($"{GetType().Name} needs the {typeof(T).Name} service.");

        private sealed class ContentLease : IApplicationRouteLease
        {
            private GameplayRouteContentLoader<TContent> _owner;
            private IResourceHandle _handle;

            public ContentLease(GameplayRouteContentLoader<TContent> owner, IResourceHandle handle)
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
