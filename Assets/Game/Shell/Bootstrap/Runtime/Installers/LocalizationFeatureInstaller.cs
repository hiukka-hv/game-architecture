using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Localization;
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

        [Tooltip("Fonts of every localized text that has no profile of its own. A game supplies its own profile " +
                 "through its feature set's Configs.")]
        [SerializeField]
        private LocalizedFontProfile fontProfile;

        // The profile a feature set supplies in place of the serialized one; kept off the scene object.
        [NonSerialized]
        private LocalizedFontProfile _fontProfile;

        public override IReadOnlyList<Type> InstallAfter =>
            InstallationDependencies;

        private GameFeatureContent _content = GameFeatureContent.Empty;

        internal override void Extend(GameFeatureContent content)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
        }

        protected override void PrepareConfiguration(GameConfigOverrides overrides)
        {
            _fontProfile = overrides.Resolve(fontProfile);
        }

        protected override void ValidateFeature()
        {
            Require(localizationConfig, nameof(localizationConfig))
                .Validate();
            Require(_fontProfile != null ? _fontProfile : fontProfile, nameof(fontProfile))
                .ValidateConfiguration();
        }

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            builder.Services.AddLocalization(
                LocalizationTableMerge.Merge(localizationConfig.CreateTables(), _content.Localization),
                localizationConfig.DefaultLocale,
                localizationConfig.FallbackLocale);
            builder.Services.AddSingleton(_fontProfile != null ? _fontProfile : fontProfile);
        }
    }
}
