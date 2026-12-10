using System;
using Game.Bootstrap;
using System.Collections.Generic;
using Game.Debugging;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Save;

namespace Game.Persistent
{
    [AddComponentMenu("Game/Persistent Services/Player Progress")]
    [DisallowMultipleComponent]
    public sealed class PlayerProgressInstaller : UnitySceneServiceInstaller
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[] { typeof(SaveServiceInstaller), typeof(LocalGuestProfileInstaller) };

        [SerializeField]
        private PlayerProgressStorageConfig storage = new PlayerProgressStorageConfig();

        public override IReadOnlyList<Type> Dependencies => ModuleDependencies;

        protected override void ConfigureServices(ServiceCollection services)
        {
            PlayerProgressStorageConfig config = storage ?? new PlayerProgressStorageConfig();
            config.Validate();
            int maximumPayloadBytes = config.MaximumPayloadBytes;
            int maximumEnvelopeBytes = config.MaximumEnvelopeBytes;
            services.AddSingleton<GamePlayerProgressCatalog>(provider =>
            {
                GamePlayerProgressCatalog catalog = new GamePlayerProgressCatalog(
                    provider.GetRequiredService<ISaveSerializer>(), maximumPayloadBytes, maximumEnvelopeBytes);
                IReadOnlyList<IPlayerProgressDefinitionContributor> contributors =
                    provider.GetServicesFromAllScopes<IPlayerProgressDefinitionContributor>();
                foreach (IPlayerProgressDefinitionContributor contributor in contributors)
                {
                    contributor.RegisterDefinitions(catalog);
                }
                catalog.Register(GameSettingsProgressDefinition.Definition, editable: false);
                catalog.Register(LegacyProgressImportData.Definition, editable: false);
                return catalog;
            });
            services.AddSingleton<GamePlayerProgressSelectionStore>(provider =>
                new GamePlayerProgressSelectionStore(provider.GetRequiredService<IVersionedSaveService>()));
            services.AddSingleton<GamePlayerProgressService>(provider => new GamePlayerProgressService(
                provider.GetRequiredService<GamePlayerProgressCatalog>(),
                provider.GetRequiredService<IVersionedSaveService>(),
                provider.GetService(typeof(DebugDataEditorRegistry)) as DebugDataEditorRegistry,
                provider.GetRequiredService<GamePlayerProgressSelectionStore>()));
            services.AddSingletonToCollection<ISceneServiceLifetime>(provider =>
                provider.GetRequiredService<GamePlayerProgressService>());
            services.AddSingleton<GamePlayerProgressLoadFlow>(provider => new GamePlayerProgressLoadFlow(
                provider.GetRequiredService<GamePlayerProgressService>()));
            services.AddSingleton<GamePlayerProgressQaSessionService>(provider => new GamePlayerProgressQaSessionService(
                provider.GetRequiredService<GamePlayerProgressService>(),
                provider.GetRequiredService<GamePlayerProgressLoadFlow>()));
            services.AddSingletonToCollection<ISceneServiceLifetime>(provider =>
                provider.GetRequiredService<GamePlayerProgressQaSessionService>());
            services.AddSingletonToCollection<ISceneServiceLifetime>(provider => new ProgressRestartRecoveryPrompt(
                provider.GetRequiredService<GamePlayerProgressLoadFlow>(),
                provider.GetRequiredService<GamePlayerProgressQaSessionService>(),
                provider.GetService<UnityApplicationContext>()?.Host,
                provider.GetRequiredService<ILogService>(),
                provider.GetService<UnityBootFailureView>()));
            services.AddSingleton<GamePlayerProgressQaLookupService>(provider =>
                new GamePlayerProgressQaLookupService());
            services.AddSingletonToCollection<ISceneServiceLifetime>(provider =>
                provider.GetRequiredService<GamePlayerProgressQaLookupService>());
            services.AddSingleton<PlayerProgressLegacyImport>(provider => new PlayerProgressLegacyImport(
                provider.GetServicesFromAllScopes<IPlayerProgressLegacyImporter>(),
                provider.GetRequiredService<GamePlayerProgressService>(),
                provider.GetRequiredService<ISaveService>(),
                provider.GetRequiredService<IVersionedSaveService>()));
        }
    }
}
