using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;

namespace UnityArchitect.Systems.Localization
{
    /// <summary>
    /// Registers the localization service in the dependency container.
    /// </summary>
    public sealed class LocalizationModule : IModule
    {
        private static readonly IReadOnlyList<Type> EmptyDependencies =
            Array.Empty<Type>();

        private readonly IReadOnlyList<LocalizationTable> _tables;
        private readonly string _defaultLocale;
        private readonly string _fallbackLocale;

        public IReadOnlyList<Type> Dependencies => EmptyDependencies;

        public LocalizationModule(
            IReadOnlyList<LocalizationTable> tables,
            string defaultLocale,
            string fallbackLocale = null)
        {
            _tables = tables
                ?? throw new ArgumentNullException(nameof(tables));
            _defaultLocale = defaultLocale;
            _fallbackLocale = fallbackLocale;
        }

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddLocalization(_tables, _defaultLocale, _fallbackLocale);
        }
    }
}
