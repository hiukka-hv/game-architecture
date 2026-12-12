using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    /// <summary>
    /// Installs screen navigation and popups into the service scope of its scene.
    /// </summary>
    [AddComponentMenu("Unity Architect/UI Navigation/UI Navigation Installer")]
    [DisallowMultipleComponent]
    public sealed class UnityUINavigationInstaller :
        UnitySceneServiceInstaller
    {
        [SerializeField]
        private string initialScreenRoute;

        [SerializeField]
        private int popupBaseSortingOrder = 100;

        [SerializeField]
        private UnityUINavigationScreen[] targets =
            Array.Empty<UnityUINavigationScreen>();

        [SerializeField]
        private UINavigationCatalog[] catalogs =
            Array.Empty<UINavigationCatalog>();

        [SerializeField]
        private Transform popupRoot;

        // Catalogs the parent scope adds to this scene (IUINavigationCatalogSource); set each time the scope prepares.
        [NonSerialized]
        private UINavigationCatalog[] _addedCatalogs = Array.Empty<UINavigationCatalog>();

        protected override void PrepareConfiguration(IServiceProvider parentProvider)
        {
            IReadOnlyList<UINavigationCatalog> added =
                (parentProvider?.GetService(typeof(IUINavigationCatalogSource)) as IUINavigationCatalogSource)
                ?.GetCatalogs(gameObject.scene.name);
            _addedCatalogs = added == null
                ? Array.Empty<UINavigationCatalog>()
                : new List<UINavigationCatalog>(added).ToArray();
        }

        private UINavigationCatalog[] AllCatalogs()
        {
            var all = new UINavigationCatalog[catalogs.Length + _addedCatalogs.Length];
            catalogs.CopyTo(all, 0);
            _addedCatalogs.CopyTo(all, catalogs.Length);
            return all;
        }

        protected override void ValidateConfiguration()
        {
            string requiredInitialScreenRoute =
                new UINavigationRequest(initialScreenRoute).Route;
            UnityUINavigationScreen[] residentTargets =
                BuildResidentTargets();
            HashSet<string> routes =
                new HashSet<string>(StringComparer.Ordinal);
            bool initialScreenFound = false;

            for (int index = 0;
                 index < residentTargets.Length;
                 index++)
            {
                UnityUINavigationScreen target = residentTargets[index];
                target.ValidateConfiguration();

                if (!routes.Add(target.Route))
                {
                    throw new InvalidOperationException(
                        $"Resident UI Navigation contains duplicate Screen " +
                        $"route '{target.Route}'.");
                }

                initialScreenFound |= string.Equals(target.Route, requiredInitialScreenRoute, StringComparison.Ordinal);
            }

            if (!initialScreenFound)
            {
                throw new InvalidOperationException(
                    $"UI Navigation initial screen route " +
                    $"'{requiredInitialScreenRoute}' must be a resident " +
                    "screen under the same UnitySceneRoot or an " +
                    "Additional Target.");
            }

            if (catalogs == null)
            {
                throw new InvalidOperationException("UI Navigation catalog list cannot be null.");
            }

            UINavigationCatalog[] allCatalogs = AllCatalogs();
            for (int index = 0; index < allCatalogs.Length; index++)
            {
                UINavigationCatalog catalog = allCatalogs[index]
                    ?? throw new InvalidOperationException(
                        $"UI Navigation catalog at index {index} is missing.");

                catalog.Validate();

                for (int entryIndex = 0;
                     entryIndex < catalog.Entries.Count;
                     entryIndex++)
                {
                    UINavigationCatalogEntry entry =
                        catalog.Entries[entryIndex];

                    if (popupRoot == null)
                    {
                        throw new InvalidOperationException(
                            $"Catalog '{catalog.name}' contains Addressable " +
                            "popup entries, but Popup Root is missing.");
                    }

                }
            }
        }

        protected override void ConfigureServices(ServiceCollection services)
        {
            UnityUINavigationScreen[] residentSnapshot =
                BuildResidentTargets();
            UINavigationCatalog[] catalogSnapshot = AllCatalogs();
            string requiredInitialScreenRoute =
                new UINavigationRequest(initialScreenRoute).Route;

            services.AddSingleton<UnityUINavigationTargetProvider>(
                provider =>
                {
                    bool hasCatalogs = catalogSnapshot.Length > 0;

                    return new UnityUINavigationTargetProvider(
                        provider,
                        residentSnapshot,
                        catalogSnapshot,
                        requiredInitialScreenRoute,
                        popupBaseSortingOrder,
                        popupRoot,
                        hasCatalogs
                            ? provider.GetRequiredService<
                                IUnityResourceService>()
                            : null,
                        hasCatalogs
                            ? provider.GetRequiredService<IResourceService>()
                            : null,
                        provider.GetService<
                            UnityArchitect.Platforms.Unity.Lifecycle.IUnityLifecycle>());
                });

            services.AddSingleton<IUINavigationTargetProvider>(
                provider =>
                    provider.GetRequiredService<
                        UnityUINavigationTargetProvider>());

            services.AddSingleton<IUINavigationPreloader>(
                provider =>
                    provider.GetRequiredService<
                        UnityUINavigationTargetProvider>());

            new UINavigationModule(requiredInitialScreenRoute, true)
                .ConfigureServices(services);

            services.AddSingleton<UnityUINavigationSceneLifetime>(
                provider =>
                    new UnityUINavigationSceneLifetime(provider));
            services.AddSingletonToCollection<ISceneServiceLifetime>(
                provider =>
                    provider.GetRequiredService<
                        UnityUINavigationSceneLifetime>());
        }

        private UnityUINavigationScreen[] BuildResidentTargets()
        {
            if (targets == null)
            {
                throw new InvalidOperationException("UI Navigation Additional Targets cannot be null.");
            }

            List<UnityUINavigationScreen> result =
                new List<UnityUINavigationScreen>(targets.Length);
            HashSet<UnityUINavigationScreen> uniqueTargets =
                new HashSet<UnityUINavigationScreen>();

            for (int index = 0; index < targets.Length; index++)
            {
                UnityUINavigationScreen target = targets[index]
                    ?? throw new InvalidOperationException(
                        $"UI Navigation Additional Target at index " +
                        $"{index} is missing.");

                ValidateTargetScene(target);

                if (!uniqueTargets.Add(target))
                {
                    throw new InvalidOperationException(
                        $"UI Navigation Additional Target '{target.name}' " +
                        "is assigned more than once.");
                }

                result.Add(target);
            }

            UnitySceneRoot sceneRoot =
                GetComponentInParent<UnitySceneRoot>(true);

            if (sceneRoot != null)
            {
                UnityUINavigationScreen[] discovered =
                    sceneRoot.GetComponentsInChildren<
                        UnityUINavigationScreen>(true);
                Array.Sort(discovered, CompareDiscoveredTargets);

                for (int index = 0;
                     index < discovered.Length;
                     index++)
                {
                    UnityUINavigationScreen target = discovered[index];
                    UnitySceneRoot owner = target
                        .GetComponentInParent<UnitySceneRoot>(true);

                    if (!ReferenceEquals(owner, sceneRoot) ||
                        !uniqueTargets.Add(target))
                    {
                        continue;
                    }

                    ValidateTargetScene(target);
                    result.Add(target);
                }
            }

            if (result.Count == 0)
            {
                throw new InvalidOperationException(
                    "UI Navigation installer requires at least one " +
                    "resident screen under the same UnitySceneRoot or in " +
                    "Additional Targets.");
            }

            return result.ToArray();
        }

        private void ValidateTargetScene(UnityUINavigationScreen target)
        {
            if (target.gameObject.scene != gameObject.scene)
            {
                throw new InvalidOperationException(
                    $"UI Navigation target '{target.name}' must belong to " +
                    "the installer's scene.");
            }
        }

        private static int CompareDiscoveredTargets(UnityUINavigationScreen left, UnityUINavigationScreen right)
        {
            return string.Compare(
                left != null ? left.Route : string.Empty,
                right != null ? right.Route : string.Empty,
                StringComparison.Ordinal);
        }
    }
}
