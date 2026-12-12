using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Save;

namespace Game.Persistent
{
    [AddComponentMenu("Game/Persistent Services/Local Guest Profile")]
    [DisallowMultipleComponent]
    public sealed class LocalGuestProfileInstaller : UnitySceneServiceInstaller
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[] { typeof(SaveServiceInstaller) };

        public override IReadOnlyList<Type> Dependencies => ModuleDependencies;

        protected override void ConfigureServices(ServiceCollection services)
        {
            services.AddSingleton<LocalGuestProfileStore>(provider =>
                new LocalGuestProfileStore(
                    provider.GetRequiredService<IVersionedSaveService>()));
        }
    }
}
