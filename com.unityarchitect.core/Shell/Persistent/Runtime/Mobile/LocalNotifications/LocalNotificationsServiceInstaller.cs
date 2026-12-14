using Game.Bootstrap;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.LocalNotifications;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Persistent
{
    [AddComponentMenu("Game/Persistent Services/Local Notifications")]
    [DisallowMultipleComponent]
    public sealed class LocalNotificationsServiceInstaller :
        UnitySceneServiceInstaller
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[] { typeof(SaveServiceInstaller) };

        [SerializeField]
        private LocalNotificationsConfig config;

        public override IReadOnlyList<Type> Dependencies =>
            ModuleDependencies;

        protected override void PrepareConfiguration(IServiceProvider parentProvider)
        {
            GameConfigOverrides overrides = GameConfigOverrides.From(parentProvider);
            config = overrides.Resolve(config);
        }

        protected override void ValidateConfiguration()
        {
            Require(config, nameof(config)).Validate();
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            new UnityLocalNotificationsModule(config)
                .ConfigureServices(services);
        }
    }
}
