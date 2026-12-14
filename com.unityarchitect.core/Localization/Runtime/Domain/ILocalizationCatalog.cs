using System;

namespace UnityArchitect.Systems.Localization
{
    /// <summary>
    /// The set of locales behind <see cref="ILocalizationService"/>, for language pickers and for loading
    /// locale tables after startup (downloaded language packs, hot updates).
    /// </summary>
    public interface ILocalizationCatalog
    {
        /// <summary>
        /// The name to show for a locale: the table's display name, else the culture's native name
        /// (for example "Tiếng Việt" for "vi"), else the locale code.
        /// </summary>
        string GetDisplayName(string locale);

        /// <summary>
        /// Adds a locale or replaces its table. Lookups stay lock-free and never mix two tables; when the table of the
        /// current locale is replaced, <see cref="ILocalizationService.LocaleChanged"/> is raised so text refreshes.
        /// </summary>
        void AddOrReplaceTable(LocalizationTable table);
    }
}
