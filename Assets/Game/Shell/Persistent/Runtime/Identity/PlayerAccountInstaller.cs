using Game.Bootstrap;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Threading;
using UnityArchitect.Systems.Save;

namespace Game.Persistent
{
    [AddComponentMenu("Game/Persistent Services/Player Account")]
    [DisallowMultipleComponent]
    public sealed class PlayerAccountInstaller : UnitySceneServiceInstaller
    {
        [SerializeField]
        private PlayerCloudConfig cloud;

        [SerializeField]
        private PlayerAccountTimingConfig timing = new PlayerAccountTimingConfig();

        public override IReadOnlyList<Type> Dependencies => new[] { typeof(PlayerProgressInstaller) };

        protected override void PrepareConfiguration(IServiceProvider parentProvider)
        {
            GameConfigOverrides overrides = GameConfigOverrides.From(parentProvider);
            cloud = overrides.Resolve(cloud);
        }

        protected override void ValidateConfiguration()
        {
            cloud?.Validate();
            (timing ?? new PlayerAccountTimingConfig()).Validate();
        }

        protected override void ConfigureServices(ServiceCollection services)
        {
            PlayerAccountTimingConfig sourceTiming = timing ?? new PlayerAccountTimingConfig();
            PlayerAccountTimingConfig capturedTiming = new PlayerAccountTimingConfig(
                sourceTiming.RestoreTimeout.TotalSeconds, sourceTiming.CommandTimeout.TotalSeconds);
            PlayerProgressCloudConfig selected = cloud?.SelectedCloud;
            string hostId = GameLoginProviderSelection.ResolveHost(Application.isEditor, Application.platform,
                selected == null ? PlayerLoginPlatformCatalog.Default : selected.PlatformCatalog);
            IReadOnlyList<PlayerLoginProviderConfig> logins = selected == null
                ? Array.Empty<PlayerLoginProviderConfig>() : selected.CaptureLogins(hostId);
            List<GameLoginProviderCatalog.Provider> choices = new List<GameLoginProviderCatalog.Provider>();
            foreach (PlayerLoginProviderConfig login in logins)
            {
                choices.Add(new GameLoginProviderCatalog.Provider(login.ProviderId, login.DisplayName,
                    new[] { hostId }));
            }
            services.AddSingleton<PlayerCloudRuntime>(provider =>
            {
                IMainThreadDispatcher dispatcher = provider.GetRequiredService<IMainThreadDispatcher>();
                return selected == null ? PlayerCloudRuntime.CreateLocalOnly(dispatcher) :
                    selected.CreateRuntime(hostId, dispatcher);
            });
            services.AddSingleton<IPlayerProgressCloudSession>(provider =>
                provider.GetRequiredService<PlayerCloudRuntime>());
            services.AddSingleton<GamePlayerCloudProgressService>(provider =>
            {
                PlayerCloudRuntime runtime = provider.GetRequiredService<PlayerCloudRuntime>();
                return new GamePlayerCloudProgressService(runtime, runtime, runtime,
                    provider.GetRequiredService<GamePlayerProgressService>(),
                    provider.GetRequiredService<GamePlayerProgressLoadFlow>(),
                    provider.GetRequiredService<IVersionedSaveService>(),
                    provider.GetRequiredService<ILogService>());
            });
            services.AddSingleton<GamePlayerCloudAutoSaveService>(provider => new GamePlayerCloudAutoSaveService(
                provider.GetRequiredService<GamePlayerCloudProgressService>(), selected?.AutoSave));
            services.AddSingleton<GamePlayerAccountService>(provider =>
            {
                PlayerCloudRuntime runtime = provider.GetRequiredService<PlayerCloudRuntime>();
                GamePlayerProgressService progress = provider.GetRequiredService<GamePlayerProgressService>();
                GamePlayerAccountService accounts = new GamePlayerAccountService(runtime, runtime.InitializeAsync,
                    () => runtime.UnavailableReason, async token => (await progress.SaveAsync(token)).Success,
                    choices.AsReadOnly(), hostId, capturedTiming,
                    provider.GetRequiredService<ILogService>());
                IPlayerProgressQaLookupProvider lookup = selected?.CreateQaLookupProvider(runtime,
                    provider.GetRequiredService<IMainThreadDispatcher>());
                if (lookup != null)
                {
                    provider.GetRequiredService<GamePlayerProgressQaLookupService>().Configure(lookup);
                }
                accounts.ConfigureProgress(provider.GetRequiredService<GamePlayerCloudProgressService>(),
                    provider.GetRequiredService<GamePlayerCloudAutoSaveService>());
                return accounts;
            });
            services.AddSingletonToCollection<ISceneServiceLifetime>(provider =>
                provider.GetRequiredService<GamePlayerAccountService>());
        }
    }
}
