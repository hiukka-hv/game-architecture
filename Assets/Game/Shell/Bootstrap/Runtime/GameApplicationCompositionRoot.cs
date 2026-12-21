using System;
using System.Collections.Generic;
using Game.Configuration;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Diagnostics;
using UnityArchitect.Platforms.Unity.UINavigation;

namespace Game.Bootstrap
{
    [AddComponentMenu("Unity Architect/Application Composition Root")]
    [DisallowMultipleComponent]
    public sealed class GameApplicationCompositionRoot :
        UnityApplicationInstaller
    {
        [SerializeField]
        private GameRuntimeConfig gameRuntimeConfig;

        private IReadOnlyList<GameFeatureSet> _featureSets;

        /// <summary>Composes with exactly these feature sets instead of the ones found in the project.</summary>
        internal void UseFeatureSets(params GameFeatureSet[] featureSets)
        {
            _featureSets = featureSets ?? throw new ArgumentNullException(nameof(featureSets));
        }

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

            GameFeatureContent content = _featureSets == null
                ? GameFeatureContent.Load()
                : GameFeatureContent.Combine(_featureSets);
            var featureInstallers = new List<GameFeatureInstaller>(
                GetComponentsInChildren<GameFeatureInstaller>(true));
            featureInstallers.AddRange(content.Installers);

            IReadOnlyList<GameFeatureInstaller> orderedInstallers =
                ResolveInstallOrder(featureInstallers);

            GameRuntimeConfig runtimeConfig = content.ConfigOverrides.Resolve(gameRuntimeConfig);
            if (runtimeConfig == null)
            {
                throw new InvalidOperationException(
                    "Assign GameRuntimeConfig on the application composition root.");
            }

            GameRuntimeOptions runtimeOptions = runtimeConfig.CreateOptions();
            builder.Services.AddSingleton(runtimeOptions);
            // One overlay state for the toasts, the FPS launcher and the Debug popup's shortcut bar and section.
            var overlays = new DebugOverlaySettings(runtimeOptions.IsDebugEnabled);
            builder.Services.AddSingleton(overlays);
            StartOnScreenLogs(runtimeOptions, context, overlays);
            builder.Services.AddSingleton(content.ConfigOverrides);
            PopupTransitionConfig popupTransitions = content.ConfigOverrides.Resolve<PopupTransitionConfig>(null);
            if (popupTransitions != null)
            {
                popupTransitions.Validate();
                builder.Services.AddSingleton(popupTransitions);
            }

            builder.Services.AddSingleton<IUINavigationCatalogSource>(content.PopupCatalogs);
            if (content.SplashScene != null)
            {
                builder.Services.AddSingleton(new Game.Flow.SplashSceneReplacement(content.SplashScene));
            }

            if (content.StartupLoadingScene != null)
            {
                builder.Services.AddSingleton(new Game.Flow.StartupLoadingSceneReplacement(content.StartupLoadingScene));
            }

            for (int index = 0;
                 index < orderedInstallers.Count;
                 index++)
            {
                if (orderedInstallers[index] is DebugFeatureInstaller debugInstaller)
                {
                    debugInstaller.ConfigureAvailability(runtimeOptions.IsDiagnosticsEnabled, overlays);
                }

                if (orderedInstallers[index] is CoreInfrastructureFeatureInstaller coreInstaller)
                {
                    coreInstaller.ConfigureLogConfig(
                        runtimeConfig.LogConfig, runtimeOptions.Mode != GameRuntimeMode.Sandbox);
                }

                orderedInstallers[index].Prepare(content);
                orderedInstallers[index].Install(
                    builder,
                    context);
            }

            foreach (GameFeatureInstaller installer in orderedInstallers)
            {
                installer.Replace(builder, context, content.IsGameInstaller(installer));
            }
        }

        private static void StartOnScreenLogs(GameRuntimeOptions options, UnityApplicationContext context,
            DebugOverlaySettings overlays)
        {
            if (!options.IsOnScreenLogEnabled || context.IsValidation)
            {
                return;
            }

            UnityRuntimeLogToasts toasts = context.Host.GetComponent<UnityRuntimeLogToasts>();
            if (toasts == null)
            {
                toasts = context.Host.AddComponent<UnityRuntimeLogToasts>();
            }

            toasts.Configure(options.MinimumOnScreenLogLevel, overlays);
        }

        private static Dictionary<Type, GameFeatureInstaller> IndexInstallersByType(
            IReadOnlyList<GameFeatureInstaller> featureInstallers)
        {
            if (featureInstallers == null)
            {
                throw new ArgumentNullException(nameof(featureInstallers));
            }

            if (featureInstallers.Count == 0)
            {
                throw new InvalidOperationException(
                    "Game application composition must contain at least one feature installer.");
            }

            var installerByType = new Dictionary<Type, GameFeatureInstaller>();

            for (int index = 0; index < featureInstallers.Count; index++)
            {
                GameFeatureInstaller installer = featureInstallers[index];

                if (installer == null)
                {
                    throw new InvalidOperationException(
                        $"Game application composition contains a null feature installer at index {index}.");
                }

                Type installerType = installer.GetType();

                if (!installerByType.TryAdd(installerType, installer))
                {
                    throw new InvalidOperationException(
                        "Game application composition contains more than one feature installer of type " +
                        $"'{installerType.FullName}'.");
                }
            }

            return installerByType;
        }

        private static IReadOnlyList<GameFeatureInstaller> ResolveInstallOrder(
            IReadOnlyList<GameFeatureInstaller> featureInstallers)
        {
            Dictionary<Type, GameFeatureInstaller> installerByType = IndexInstallersByType(featureInstallers);

            ValidateInstallAfterContracts(installerByType);

            List<Type> unresolvedTypes =
                new List<Type>(installerByType.Keys);
            unresolvedTypes.Sort(CompareTypes);

            HashSet<Type> installedTypes =
                new HashSet<Type>();
            List<GameFeatureInstaller> orderedInstallers =
                new List<GameFeatureInstaller>(featureInstallers.Count);

            while (unresolvedTypes.Count > 0)
            {
                int readyIndex = FindReadyInstallerIndex(
                    unresolvedTypes,
                    installerByType,
                    installedTypes);

                if (readyIndex < 0)
                {
                    throw new InvalidOperationException(
                        "Game feature installer order contains a cycle: " +
                        string.Join(
                            ", ",
                            unresolvedTypes.ConvertAll(
                                type => type.FullName)) +
                        ".");
                }

                Type readyType = unresolvedTypes[readyIndex];
                unresolvedTypes.RemoveAt(readyIndex);
                installedTypes.Add(readyType);
                orderedInstallers.Add(installerByType[readyType]);
            }

            return orderedInstallers;
        }

        private static void ValidateInstallAfterContracts(
            IReadOnlyDictionary<Type, GameFeatureInstaller> installerByType)
        {
            foreach (KeyValuePair<Type, GameFeatureInstaller> pair
                     in installerByType)
            {
                IReadOnlyList<Type> dependencies =
                    pair.Value.InstallAfter;

                if (dependencies == null)
                {
                    throw new InvalidOperationException(
                        $"Feature installer '{pair.Key.FullName}' returned " +
                        $"a null {nameof(GameFeatureInstaller.InstallAfter)} " +
                        "collection.");
                }

                HashSet<Type> uniqueDependencies =
                    new HashSet<Type>();

                for (int index = 0;
                     index < dependencies.Count;
                     index++)
                {
                    Type dependencyType = dependencies[index];

                    if (dependencyType == null)
                    {
                        throw new InvalidOperationException(
                            $"Feature installer '{pair.Key.FullName}' has a " +
                            $"null {nameof(GameFeatureInstaller.InstallAfter)} " +
                            $"entry at index {index}.");
                    }

                    if (dependencyType == pair.Key)
                    {
                        throw new InvalidOperationException(
                            $"Feature installer '{pair.Key.FullName}' cannot " +
                            "install after itself.");
                    }

                    if (!uniqueDependencies.Add(dependencyType))
                    {
                        throw new InvalidOperationException(
                            $"Feature installer '{pair.Key.FullName}' declares " +
                            $"'{dependencyType.FullName}' more than once in " +
                            $"{nameof(GameFeatureInstaller.InstallAfter)}.");
                    }

                    if (!installerByType.ContainsKey(dependencyType))
                    {
                        throw new InvalidOperationException(
                            $"Feature installer '{pair.Key.FullName}' must " +
                            $"install after missing feature installer " +
                            $"'{dependencyType.FullName}'.");
                    }
                }
            }
        }

        private static int FindReadyInstallerIndex(
            IReadOnlyList<Type> unresolvedTypes,
            IReadOnlyDictionary<Type, GameFeatureInstaller> installerByType,
            ISet<Type> installedTypes)
        {
            for (int index = 0;
                 index < unresolvedTypes.Count;
                 index++)
            {
                IReadOnlyList<Type> dependencies =
                    installerByType[unresolvedTypes[index]].InstallAfter;
                bool isReady = true;

                for (int dependencyIndex = 0;
                     dependencyIndex < dependencies.Count;
                     dependencyIndex++)
                {
                    if (!installedTypes.Contains(
                            dependencies[dependencyIndex]))
                    {
                        isReady = false;
                        break;
                    }
                }

                if (isReady)
                {
                    return index;
                }
            }

            return -1;
        }

        private static int CompareTypes(
            Type left,
            Type right)
        {
            return string.Compare(
                left.FullName,
                right.FullName,
                StringComparison.Ordinal);
        }
    }
}
