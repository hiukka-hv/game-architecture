using System;
using Game.Flow;
using Game.Loading;
using Game.Settings;
using Game.Splash;
using Game.Startup;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Save;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Save;
using UnityArchitect.Systems.Scene;
using UnityArchitect.Systems.Startup;

namespace Game.Bootstrap
{
    public sealed class GameApplicationInstaller :
        UnityApplicationInstaller
    {
        [Header("Flow")]
        [SerializeField]
        private GameFlowConfig flowConfig;

        [SerializeField]
        private GameStartupConfig startupConfig;

        [Header("Splash")]
        [SerializeField]
        private SplashConfig splashConfig;

        [Header("Loading")]
        [SerializeField]
        private LoadingConfig loadingConfig;

        [Header("Transition")]
        [SerializeField]
        private TransitionConfig transitionConfig;

        [SerializeField]
        private UnityTransitionView transitionView;

        [Header("Settings")]
        [SerializeField]
        private GameSettingsDefaults settingsDefaults;

        [Header("Save")]
        [SerializeField]
        private string saveDirectoryName = "Saves";

        public override void Install(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            if (builder == null)
            {
                throw new ArgumentNullException(nameof(builder));
            }

            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            ValidateReferences();
            ValidateConfigurations();

            RegisterConfigurations(builder);
            RegisterRuntimeState(builder);
            RegisterModules(builder, context);
        }

        private void RegisterConfigurations(
            ApplicationBuilder builder)
        {
            builder.Services.AddSingleton(
                flowConfig);

            builder.Services.AddSingleton(
                startupConfig);

            builder.Services.AddSingleton(
                splashConfig);

            builder.Services.AddSingleton(
                loadingConfig);

            builder.Services.AddSingleton(
                transitionConfig);

            builder.Services.AddSingleton(
                settingsDefaults);
        }

        private void RegisterRuntimeState(
            ApplicationBuilder builder)
        {
            GameSettings settings =
                new GameSettings(
                    settingsDefaults);

            builder.Services.AddSingleton(
                settings);
        }

        private void RegisterModules(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            builder.Modules.Add(
                new SceneModule(
                    CreateSceneRegistry()));

            builder.Modules.Add(
                new UnitySceneModule());

            builder.Modules.Add(
                new SaveModule());

            builder.Modules.Add(
                new UnitySaveModule(
                    saveDirectoryName));

            builder.Modules.Add(
                new UnityTransitionModule(
                    context,
                    transitionView,
                    transitionConfig));

            builder.Modules.Add(
                new StartupModule(
                    CreateCoreStartupTasks,
                    CreateGameStartupTasks));

            builder.Modules.Add(
                new SplashFlowModule());

            builder.Modules.Add(
                new LoadingFlowModule(
                    loadingConfig));

            builder.Modules.Add(
                new GameFlowModule());
        }

        private SceneRegistry CreateSceneRegistry()
        {
            return new SceneRegistry()
                .Add(
                    new SceneDefinition(
                        flowConfig.SplashSceneId,
                        flowConfig.SplashSceneAsset))
                .Add(
                    new SceneDefinition(
                        flowConfig.LoadingSceneId,
                        flowConfig.LoadingSceneAsset))
                .Add(
                    new SceneDefinition(
                        flowConfig.MenuSceneId,
                        flowConfig.MenuSceneAsset))
                .Add(
                    new SceneDefinition(
                        flowConfig.PersistentSceneId,
                        flowConfig.PersistentSceneAsset,
                        true));
        }

        private StartupTaskCollection CreateCoreStartupTasks(
            IServiceProvider serviceProvider)
        {
            if (serviceProvider == null)
            {
                throw new ArgumentNullException(
                    nameof(serviceProvider));
            }

            ISaveService saveService =
                serviceProvider
                    .GetRequiredService<ISaveService>();

            ISceneService sceneService =
                serviceProvider
                    .GetRequiredService<ISceneService>();

            GameSettings settings =
                serviceProvider
                    .GetRequiredService<GameSettings>();

            return new StartupTaskCollection()
                .Add(
                    new LoadSettingsStartupTask(
                        saveService,
                        settings,
                        startupConfig.SettingsSaveKey,
                        startupConfig.LoadSettingsOrder))
                .Add(
                    new LoadPersistentSceneStartupTask(
                        sceneService,
                        flowConfig.PersistentSceneId,
                        startupConfig.LoadPersistentSceneOrder));
        }

        private StartupTaskCollection CreateGameStartupTasks(
            IServiceProvider serviceProvider)
        {
            if (serviceProvider == null)
            {
                throw new ArgumentNullException(
                    nameof(serviceProvider));
            }

            return new StartupTaskCollection();
        }

        private void ValidateReferences()
        {
            ValidateReference(
                flowConfig,
                nameof(flowConfig));

            ValidateReference(
                startupConfig,
                nameof(startupConfig));

            ValidateReference(
                splashConfig,
                nameof(splashConfig));

            ValidateReference(
                loadingConfig,
                nameof(loadingConfig));

            ValidateReference(
                transitionConfig,
                nameof(transitionConfig));

            ValidateReference(
                transitionView,
                nameof(transitionView));

            ValidateReference(
                settingsDefaults,
                nameof(settingsDefaults));
        }

        private void ValidateConfigurations()
        {
            flowConfig.Validate();
            startupConfig.Validate();
            splashConfig.Validate();
            loadingConfig.Validate();
            transitionConfig.Validate();
            settingsDefaults.Validate();

            if (string.IsNullOrWhiteSpace(
                    saveDirectoryName))
            {
                throw new InvalidOperationException(
                    "Save directory name is not configured.");
            }
        }

        private static void ValidateReference(
            UnityEngine.Object reference,
            string fieldName)
        {
            if (reference == null)
            {
                throw new InvalidOperationException(
                    $"Game application reference '{fieldName}' is not assigned.");
            }
        }
    }
}
