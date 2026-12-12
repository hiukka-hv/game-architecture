using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.GameDebug
{
    public static class GameDebugServiceCollectionExtensions
    {
        /// <summary>
        /// Registers a debug section in a scene installer. The Debug popup lives in the Persistent scene, so the
        /// scene hands its sections over while it is open and takes them back when it closes. App-wide sections
        /// registered in a Persistent installer show as well.
        /// </summary>
        public static ServiceCollection AddGameDebugSection(this ServiceCollection services,
            Func<IServiceProvider, IGameDebugSection> factory)
        {
            AddPublisher(services, factory);
            services.AddSingletonToCollection(factory);
            return services;
        }

        /// <summary>
        /// Registers a floating debug button in a scene installer. It shows over the game while the scene is open,
        /// only in builds that allow debug.
        /// </summary>
        public static ServiceCollection AddGameDebugShortcut(this ServiceCollection services,
            Func<IServiceProvider, GameDebugShortcut> factory)
        {
            AddPublisher(services, factory);
            services.AddSingletonToCollection(factory);
            return services;
        }

        private static void AddPublisher(ServiceCollection services, object factory)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            if (factory == null)
            {
                throw new ArgumentNullException(nameof(factory));
            }

            if (!services.ContainsCollection<IGameDebugSection>() && !services.ContainsCollection<GameDebugShortcut>())
            {
                services.AddSingletonToCollection<ISceneServiceLifetime>(provider => new Publisher(provider));
            }
        }

        private sealed class Publisher : ISceneServiceLifetime
        {
            private readonly IServiceProvider _services;
            private IDisposable _sections;
            private IDisposable _shortcuts;

            public Publisher(IServiceProvider services) => _services = services;

            public UniTask InitializeAsync(CancellationToken cancellationToken = default)
            {
                _sections = Find<GameDebugSceneSections>()?.Add(_services.GetServices<IGameDebugSection>());
                _shortcuts = Find<GameDebugShortcuts>()?.Add(_services.GetServices<GameDebugShortcut>());
                return UniTask.CompletedTask;
            }

            public UniTask ShutdownAsync(CancellationToken cancellationToken = default)
            {
                _sections?.Dispose();
                _shortcuts?.Dispose();
                _sections = null;
                _shortcuts = null;
                return UniTask.CompletedTask;
            }

            private T Find<T>() where T : class =>
                _services.GetService(typeof(T)) as T
                ?? (_services.GetService(typeof(ISharedServiceProvider)) as IServiceProvider)?.GetService(typeof(T)) as T;
        }
    }
}
