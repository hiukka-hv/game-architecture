using System;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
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

        protected override void ValidateConfiguration()
        {
            _ = new UINavigationRequest(initialScreenRoute);

            if (targets == null || targets.Length == 0)
            {
                throw new InvalidOperationException(
                    "UI Navigation installer requires at least one target.");
            }

            for (int index = 0; index < targets.Length; index++)
            {
                UnityUINavigationScreen target = targets[index]
                    ?? throw new InvalidOperationException(
                        $"UI Navigation target at index {index} is missing.");

                if (target.gameObject.scene != gameObject.scene)
                {
                    throw new InvalidOperationException(
                        $"UI Navigation target '{target.name}' must belong to the installer's scene.");
                }

                target.ValidateConfiguration();
            }

            if (catalogs == null)
            {
                throw new InvalidOperationException(
                    "UI Navigation catalog list cannot be null.");
            }

            for (int index = 0; index < catalogs.Length; index++)
            {
                UINavigationCatalog catalog = catalogs[index]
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

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            UnityUINavigationScreen[] residentSnapshot =
                (UnityUINavigationScreen[])targets.Clone();
            UINavigationCatalog[] catalogSnapshot =
                (UINavigationCatalog[])catalogs.Clone();

            services.AddSingleton<UnityUINavigationTargetProvider>(
                provider =>
                {
                    bool hasCatalogs = catalogSnapshot.Length > 0;

                    return new UnityUINavigationTargetProvider(
                        provider,
                        residentSnapshot,
                        catalogSnapshot,
                        initialScreenRoute,
                        popupBaseSortingOrder,
                        popupRoot,
                        hasCatalogs
                            ? provider.GetRequiredService<
                                IUnityResourceService>()
                            : null,
                        hasCatalogs
                            ? provider.GetRequiredService<IResourceService>()
                            : null);
                });

            services.AddSingleton<IUINavigationTargetProvider>(
                provider =>
                    provider.GetRequiredService<
                        UnityUINavigationTargetProvider>());

            services.AddSingleton<IUINavigationPreloader>(
                provider =>
                    provider.GetRequiredService<
                        UnityUINavigationTargetProvider>());

            new UINavigationModule(
                    initialScreenRoute,
                    true)
                .ConfigureServices(services);

            services.AddSingleton<UnityUINavigationSceneLifetime>(
                provider =>
                    new UnityUINavigationSceneLifetime(provider));
            services.AddSingletonToCollection<ISceneServiceLifetime>(
                provider =>
                    provider.GetRequiredService<
                        UnityUINavigationSceneLifetime>());
        }
    }
}
