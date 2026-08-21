using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.IAP;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Persistent
{
    [AddComponentMenu("Game/Persistent Services/IAP")]
    [DisallowMultipleComponent]
    public sealed class IAPServiceInstaller :
        UnitySceneServiceInstaller
    {
        [SerializeField]
        private IAPConfiguration configuration;

        protected override void ValidateConfiguration()
        {
            Require(configuration, nameof(configuration)).Validate();
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            new UnityIAPModule(configuration)
                .ConfigureServices(services);
        }
    }
}
