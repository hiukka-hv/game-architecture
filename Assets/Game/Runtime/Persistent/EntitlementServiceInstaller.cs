using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Entitlements;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Persistent
{
    [AddComponentMenu("Game/Persistent Services/Entitlements")]
    [DisallowMultipleComponent]
    public sealed class EntitlementServiceInstaller :
        UnitySceneServiceInstaller
    {
        [SerializeField]
        private EntitlementCatalog catalog;

        [Tooltip(
            "Project adapter that reads verified ownership from Save, " +
            "a trusted backend, a platform account, or a composition of them.")]
        [SerializeField]
        private UnityEntitlementProviderFactoryAsset providerFactory;

        protected override void ValidateConfiguration()
        {
            EntitlementCatalog requiredCatalog =
                Require(catalog, nameof(catalog));
            requiredCatalog.Validate();
            Require(providerFactory, nameof(providerFactory))
                .Validate(requiredCatalog);
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            new UnityEntitlementModule(catalog, providerFactory)
                .ConfigureServices(services);
        }
    }
}
