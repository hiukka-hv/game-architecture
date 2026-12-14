using Game.Bootstrap;
using System;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Privacy;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Persistent
{
    [AddComponentMenu("Game/Persistent Services/Privacy")]
    [DisallowMultipleComponent]
    public sealed class PrivacyServiceInstaller :
        UnitySceneServiceInstaller
    {
        [SerializeField]
        private PrivacyConfiguration configuration;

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
            new UnityPrivacyModule(configuration).ConfigureServices(services);
        }
    }
}
