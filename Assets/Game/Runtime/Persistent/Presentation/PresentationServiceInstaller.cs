using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Audio;
using UnityArchitect.Systems.Haptics;
using UnityArchitect.Systems.Presentation;

namespace Game.Persistent
{
    [AddComponentMenu("Game/Persistent Services/Presentation")]
    [DisallowMultipleComponent]
    public sealed class PresentationServiceInstaller :
        UnitySceneServiceInstaller
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[] { typeof(AudioServiceInstaller) };

        [SerializeField]
        private UiFeedbackConfig uiFeedbackConfig;

        public override IReadOnlyList<Type> Dependencies =>
            ModuleDependencies;

        protected override void ValidateConfiguration()
        {
            Require(uiFeedbackConfig, nameof(uiFeedbackConfig)).Validate();
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            services.AddSingleton<GameUiFeedbackService>(
                provider => new GameUiFeedbackService(
                    uiFeedbackConfig,
                    provider.GetRequiredService<IAudioService>(),
                    provider.GetService<IHapticsService>()));
            services.AddSingleton<IUiFeedbackService>(
                provider => provider.GetRequiredService<
                    GameUiFeedbackService>());
        }
    }
}
