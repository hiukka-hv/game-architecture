using System;
using System.Collections.Generic;
using Game.Flow;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Systems.Localization;

namespace Game.Bootstrap
{
    [AddComponentMenu("Unity Architect/Features/Localization")]
    [DisallowMultipleComponent]
    public sealed class LocalizationFeatureInstaller :
        GameFeatureInstaller
    {
        private static readonly IReadOnlyList<Type> InstallationDependencies =
            new[] { typeof(CoreInfrastructureFeatureInstaller) };

        [SerializeField]
        private LocalizationConfig localizationConfig;

        [Tooltip("Address of the shell's font profile, loaded at startup when no feature set supplies a " +
                 "LocalizedFontProfile in its Configs. An address keeps the shell's fonts out of a game's build.")]
        [SerializeField]
        [ResourceAddress(typeof(LocalizedFontProfile))]
        private string fontProfileAddress = "LocalizedFontProfile";

        // The profile a feature set supplies; kept off the scene object.
        [NonSerialized]
        private LocalizedFontProfile _suppliedFontProfile;

        public override IReadOnlyList<Type> InstallAfter =>
            InstallationDependencies;

        private GameFeatureContent _content = GameFeatureContent.Empty;

        internal override void Extend(GameFeatureContent content)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
        }

        protected override void PrepareConfiguration(GameConfigOverrides overrides)
        {
            _suppliedFontProfile = overrides.Resolve<LocalizedFontProfile>(null);
        }

        protected override void ValidateFeature()
        {
            Require(localizationConfig, nameof(localizationConfig))
                .Validate();
            if (_suppliedFontProfile != null)
            {
                _suppliedFontProfile.ValidateConfiguration();
            }
            else if (string.IsNullOrWhiteSpace(fontProfileAddress))
            {
                throw new InvalidOperationException("Feature reference 'fontProfileAddress' is not assigned.");
            }
        }

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            builder.Services.AddLocalization(
                LocalizationTableMerge.Merge(localizationConfig.CreateTables(), _content.Localization),
                localizationConfig.DefaultLocale,
                localizationConfig.FallbackLocale);
            LocalizedFontProfile supplied = _suppliedFontProfile;
            string address = fontProfileAddress;
            builder.Services.AddSingleton(_ => new GameFontProfile(supplied, address));
            builder.Services.AddSingleton<ILocalizedFontProfileSource>(
                provider => provider.GetRequiredService<GameFontProfile>());
        }
    }
}
