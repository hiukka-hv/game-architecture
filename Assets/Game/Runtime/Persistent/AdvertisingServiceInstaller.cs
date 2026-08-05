using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Advertising;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Persistent
{
    [AddComponentMenu("Game/Persistent Services/Advertising")]
    [DisallowMultipleComponent]
    public sealed class AdvertisingServiceInstaller :
        UnitySceneServiceInstaller
    {
        [SerializeField]
        private AdvertisingCatalog catalog;

        [Tooltip(
            "Required project/provider adapter. Keep MAX, AdMob or another " +
            "SDK in its own optional assembly and factory asset.")]
        [SerializeField]
        private UnityAdvertisingProviderFactoryAsset providerFactory;

        protected override void ValidateConfiguration()
        {
            AdvertisingCatalog requiredCatalog =
                Require(catalog, nameof(catalog));
            requiredCatalog.Validate();
            Require(providerFactory, nameof(providerFactory))
                .Validate(requiredCatalog);
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            new UnityAdvertisingModule(catalog, providerFactory)
                .ConfigureServices(services);
        }
    }
}
