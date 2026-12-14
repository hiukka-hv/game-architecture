using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Systems.Localization;

namespace UnityArchitect.Platforms.Unity.Localization
{
    /// <summary>
    /// Registers localization for Unity from a <see cref="LocalizationConfig"/>.
    /// </summary>
    public sealed class UnityLocalizationModule : IModule
    {
        private static readonly IReadOnlyList<Type> NoDependencies =
            Array.Empty<Type>();

        private readonly LocalizationConfig _config;

        public IReadOnlyList<Type> Dependencies => NoDependencies;

        public UnityLocalizationModule(LocalizationConfig config)
        {
            _config = config
                ?? throw new ArgumentNullException(nameof(config));
        }

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddLocalization(_config.CreateTables(), _config.DefaultLocale, _config.FallbackLocale);
        }
    }
}
