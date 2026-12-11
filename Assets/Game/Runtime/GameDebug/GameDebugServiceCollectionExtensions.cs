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
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            if (factory == null)
            {
                throw new ArgumentNullException(nameof(factory));
            }

            if (!services.ContainsCollection<IGameDebugSection>())
            {
                services.AddSingletonToCollection<ISceneServiceLifetime>(provider => new Publisher(provider));
            }

            services.AddSingletonToCollection(factory);
            return services;
        }

        private sealed class Publisher : ISceneServiceLifetime
        {
            private readonly IServiceProvider _services;
            private IDisposable _registration;

            public Publisher(IServiceProvider services) => _services = services;

            public UniTask InitializeAsync(CancellationToken cancellationToken = default)
            {
                GameDebugSceneSections sections = Find(_services);
                _registration = sections?.Add(_services.GetServices<IGameDebugSection>());
                return UniTask.CompletedTask;
            }

            public UniTask ShutdownAsync(CancellationToken cancellationToken = default)
            {
                _registration?.Dispose();
                _registration = null;
                return UniTask.CompletedTask;
            }

            private static GameDebugSceneSections Find(IServiceProvider services) =>
                services.GetService(typeof(GameDebugSceneSections)) as GameDebugSceneSections
                ?? (services.GetService(typeof(ISharedServiceProvider)) as IServiceProvider)
                ?.GetService(typeof(GameDebugSceneSections)) as GameDebugSceneSections;
        }
    }
}
