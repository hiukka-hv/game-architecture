using Game.Bootstrap;
using System;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Save;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Save;

namespace Game.Persistent
{
    [AddComponentMenu("Game/Persistent Services/Save")]
    [DisallowMultipleComponent]
    public sealed class SaveServiceInstaller :
        UnitySceneServiceInstaller
    {
        [SerializeField]
        private SaveConfig saveConfig;

        protected override void PrepareConfiguration(IServiceProvider parentProvider)
        {
            GameConfigOverrides overrides = GameConfigOverrides.From(parentProvider);
            saveConfig = overrides.Resolve(saveConfig);
        }

        protected override void ValidateConfiguration()
        {
            Require(saveConfig, nameof(saveConfig)).Validate();
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            new SaveModule().ConfigureServices(services);
            new UnitySaveModule(saveConfig).ConfigureServices(services);
        }
    }
}
