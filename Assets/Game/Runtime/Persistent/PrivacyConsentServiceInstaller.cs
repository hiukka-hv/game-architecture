using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Privacy;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Persistent
{
    [AddComponentMenu("Game/Persistent Services/Privacy Consent")]
    [DisallowMultipleComponent]
    public sealed class PrivacyConsentServiceInstaller :
        UnitySceneServiceInstaller
    {
        [SerializeField]
        private PrivacyConsentCatalog catalog;

        [Tooltip(
            "Project CMP/platform adapter. It determines applicable " +
            "requirements, persists decisions, and owns native consent UI.")]
        [SerializeField]
        private UnityPrivacyConsentProviderFactoryAsset providerFactory;

        protected override void ValidateConfiguration()
        {
            PrivacyConsentCatalog requiredCatalog =
                Require(catalog, nameof(catalog));
            requiredCatalog.Validate();
            Require(providerFactory, nameof(providerFactory))
                .Validate(requiredCatalog);
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            new UnityPrivacyModule(catalog, providerFactory)
                .ConfigureServices(services);
        }
    }
}
