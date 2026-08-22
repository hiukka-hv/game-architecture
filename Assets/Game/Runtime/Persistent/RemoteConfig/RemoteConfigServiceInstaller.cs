using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.RemoteConfig;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Persistent
{
    [AddComponentMenu(
        "Game/Persistent Services/Remote Config")]
    [DisallowMultipleComponent]
    public sealed class RemoteConfigServiceInstaller :
        UnitySceneServiceInstaller
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[]
            {
                typeof(SaveServiceInstaller)
            };

        [SerializeField]
        private RemoteConfigConfig config;

        public override IReadOnlyList<Type> Dependencies =>
            ModuleDependencies;

        protected override void ValidateConfiguration()
        {
            Require(config, nameof(config)).Validate();
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            new UnityRemoteConfigModule(config)
                .ConfigureServices(services);
        }
    }
}
