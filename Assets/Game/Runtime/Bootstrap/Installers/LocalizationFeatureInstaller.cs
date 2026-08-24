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
                localizationConfig.CreateTables(),
                localizationConfig.DefaultLocale,
                localizationConfig.FallbackLocale);
        }
    }
}
