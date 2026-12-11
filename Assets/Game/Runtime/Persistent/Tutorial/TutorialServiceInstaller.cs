using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Persistent;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.Tutorial;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Time;
using UnityArchitect.Systems.Tutorial;
using UnityEngine;

namespace Game.Tutorial
{
    /// <summary>
    /// Adds the tutorial service, saved in player progress, with analytics, and creates the overlay below this
    /// object. Games add tutorials to the config's catalog and raise signals through <see cref="ITutorialService"/>;
    /// run-time targets are added with <c>TutorialOverlay.AddResolver</c> on <see cref="TutorialOverlayHost"/>.
    /// </summary>
    [AddComponentMenu("Game/Persistent Services/Tutorial")]
    [DisallowMultipleComponent]
    public sealed class TutorialServiceInstaller : UnitySceneServiceInstaller
    {
        private static readonly IReadOnlyList<Type> InstallerDependencies = new[] { typeof(PlayerProgressInstaller) };

        [SerializeField] private TutorialConfig configuration;

        public override IReadOnlyList<Type> Dependencies => InstallerDependencies;

        protected override void ValidateConfiguration()
        {
            Require(configuration, nameof(configuration)).Validate();
        }

        protected override void ConfigureServices(ServiceCollection services)
        {
            services.AddSingleton(configuration);
            services.AddSingletonToCollection<IPlayerProgressDefinitionContributor>(
                provider => new TutorialProgressStore());
            services.AddSingleton<ITutorialProgressStore>(provider => new TutorialProgressStore(
                provider.GetRequiredService<GamePlayerProgressService>(), provider.GetService<ILogService>()));
            services.AddSingleton<ITutorialService>(provider =>
                new TutorialService(provider.GetRequiredService<ITutorialProgressStore>()));
            services.AddSingleton(provider => new TutorialOverlayHost(configuration, transform,
                provider.GetRequiredService<ITutorialService>(), provider.GetService<IGameClock>(),
                provider.GetService<IAnalyticsService>()));
            services.AddSingletonToCollection<ISceneServiceLifetime>(
                provider => provider.GetRequiredService<TutorialOverlayHost>());
        }
    }

    /// <summary>
    /// Registers the catalog's tutorials, creates the overlay below the installer and binds it, and tracks
    /// analytics; shutdown unbinds and destroys the overlay. Main thread only.
    /// </summary>
    public sealed class TutorialOverlayHost : ISceneServiceLifetime
    {
        private readonly TutorialConfig _config;
        private readonly Transform _parent;
        private readonly ITutorialService _service;
        private readonly IGameClock _clock;
        private readonly IAnalyticsService _analytics;
        private TutorialAnalyticsObserver _observer;

        internal TutorialOverlayHost(TutorialConfig config, Transform parent, ITutorialService service,
            IGameClock clock, IAnalyticsService analytics)
        {
            _config = config;
            _parent = parent;
            _service = service;
            _clock = clock;
            _analytics = analytics;
        }

        /// <summary>The overlay, once initialized; add run-time target resolvers to it.</summary>
        public TutorialOverlay Overlay { get; private set; }

        public UniTask InitializeAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Overlay != null)
            {
                return UniTask.CompletedTask;
            }

            _config.Catalog.RegisterAll(_service);
            _observer = new TutorialAnalyticsObserver(_analytics, _service);
            Overlay = UnityEngine.Object.Instantiate(_config.OverlayPrefab, _parent, false);
            Overlay.Bind(_service, _clock);
            return UniTask.CompletedTask;
        }

        public UniTask ShutdownAsync(CancellationToken cancellationToken = default)
        {
            _service.Stop();
            _observer?.Dispose();
            _observer = null;
            if (Overlay != null)
            {
                Overlay.Unbind();
                UnityEngine.Object.Destroy(Overlay.gameObject);
                Overlay = null;
            }

            return UniTask.CompletedTask;
        }
    }
}
