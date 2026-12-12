using Game.Bootstrap;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.IAP;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Persistent.IAP
{
    [AddComponentMenu("Game/Persistent Services/IAP")]
    [DisallowMultipleComponent]
    public sealed class IAPServiceInstaller :
        UnitySceneServiceInstaller
    {
        private static readonly IReadOnlyList<Type> InstallerDependencies =
            new[] { typeof(SaveServiceInstaller) };

        [SerializeField]
        private IAPConfiguration configuration;

        public override IReadOnlyList<Type> Dependencies =>
            InstallerDependencies;

        protected override void PrepareConfiguration(IServiceProvider parentProvider)
        {
            GameConfigOverrides overrides = GameConfigOverrides.From(parentProvider);
            configuration = overrides.Resolve(configuration);
        }

        protected override void ValidateConfiguration()
        {
            Require(configuration, nameof(configuration)).Validate();
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            if (configuration.PurchaseProcessorFactory is GameIAPPurchaseProcessorFactory entitlementFactory)
            {
                entitlementFactory.RegisterEntitlement(services);
            }

            new UnityIAPModule(configuration).ConfigureServices(services);
        }
    }
}
