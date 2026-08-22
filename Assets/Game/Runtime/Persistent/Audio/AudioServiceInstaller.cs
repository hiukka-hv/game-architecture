using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Audio;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Audio;

namespace Game.Persistent
{
    [AddComponentMenu("Game/Persistent Services/Audio")]
    [DisallowMultipleComponent]
    public sealed class AudioServiceInstaller :
        UnitySceneServiceInstaller
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[] { typeof(SettingsServiceInstaller) };

        [SerializeField]
        private UnityAudioHost host;

        public override IReadOnlyList<Type> Dependencies =>
            ModuleDependencies;

        protected override void ValidateConfiguration()
        {
            Require(host, nameof(host));
            host.ValidateConfiguration();

            if (host.gameObject.scene != gameObject.scene)
            {
                throw new InvalidOperationException(
                    "Audio host must belong to the same scene as its installer.");
            }
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            services
                .AddAudioServices()
                .AddUnityAudio(host);

            services.AddSingleton<
                AudioSettingsSynchronizer>();

            services.AddSingletonToCollection<
                ISceneServiceLifetime>(
                    serviceProvider =>
                        serviceProvider.GetRequiredService<
                            AudioSettingsSynchronizer>());
        }
    }
}
