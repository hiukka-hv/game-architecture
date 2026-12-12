using Game.Bootstrap;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.Scripting.APIUpdating;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Audio;
using UnityArchitect.Systems.Haptics;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;

namespace Game.Persistent
{
    [MovedFrom(
        true,
        sourceNamespace: "Game.Persistent",
        sourceAssembly: "UnityArchitect.Game",
        sourceClassName: "PresentationServiceInstaller")]
    [AddComponentMenu("Game/Persistent Services/UI Sensory Feedback")]
    [DisallowMultipleComponent]
    public sealed class UiSensoryFeedbackServiceInstaller :
        UnitySceneServiceInstaller
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[] { typeof(AudioServiceInstaller) };

        [SerializeField]
        [FormerlySerializedAs("uiFeedbackConfig")]
        private UiSensoryFeedbackProfile uiSensoryFeedbackProfile;

        public override IReadOnlyList<Type> Dependencies =>
            ModuleDependencies;

        protected override void PrepareConfiguration(IServiceProvider parentProvider)
        {
            GameConfigOverrides overrides = GameConfigOverrides.From(parentProvider);
            uiSensoryFeedbackProfile = overrides.Resolve(uiSensoryFeedbackProfile);
        }

        protected override void ValidateConfiguration()
        {
            Require(
                uiSensoryFeedbackProfile,
                nameof(uiSensoryFeedbackProfile)).Validate();
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            services.AddSingleton<GameUiSensoryFeedbackService>(
                provider => new GameUiSensoryFeedbackService(
                    uiSensoryFeedbackProfile,
                    provider.GetRequiredService<IAudioService>(),
                    provider.GetService<IHapticsService>()));
            services.AddSingleton<IUiSensoryFeedbackService>(
                provider => provider.GetRequiredService<
                    GameUiSensoryFeedbackService>());
            services.AddSingletonToCollection<ISceneServiceLifetime>(
                provider => new UiSensoryFeedbackAudioPreloader(
                    uiSensoryFeedbackProfile,
                    provider.GetService<IAudioSfxBank>(),
                    provider.GetRequiredService<ILogService>()));
        }
    }
}
