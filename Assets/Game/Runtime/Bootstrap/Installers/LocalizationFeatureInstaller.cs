using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.Application;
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

        public override IReadOnlyList<Type> InstallAfter =>
            InstallationDependencies;

        private GameFeatureContent _content = GameFeatureContent.Empty;

        internal override void Extend(GameFeatureContent content)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
        }

        protected override void ValidateFeature()
        {
            Require(localizationConfig, nameof(localizationConfig))
                .Validate();
        }

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            builder.Services.AddLocalization(
                LocalizationTableMerge.Merge(localizationConfig.CreateTables(), _content.Localization),
                localizationConfig.DefaultLocale,
                localizationConfig.FallbackLocale);
        }
    }
}
