using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Systems.Localization
{
    /// <summary>
    /// Registration helpers for the localization service.
    /// </summary>
    public static class LocalizationServiceCollectionExtensions
    {
        public static ServiceCollection AddLocalization(
            this ServiceCollection services,
            IReadOnlyList<LocalizationTable> tables,
            string defaultLocale,
            string fallbackLocale = null)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddSingleton<LocalizationService>(
                provider => new LocalizationService(
                    tables,
                    defaultLocale,
                    fallbackLocale,
                    provider.GetService(typeof(ILocalizationMissingKeyObserver)) as ILocalizationMissingKeyObserver));
            services.AddSingleton<ILocalizationService>(provider => provider.GetRequiredService<LocalizationService>());
            services.AddSingleton<ILocalizationCatalog>(provider => provider.GetRequiredService<LocalizationService>());

            return services;
        }
    }
}
