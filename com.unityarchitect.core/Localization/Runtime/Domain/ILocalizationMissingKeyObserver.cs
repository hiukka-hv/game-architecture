namespace UnityArchitect.Systems.Localization
{
    /// <summary>
    /// Told once per key when a lookup finds no value in the current, regional or fallback locale, so a missing
    /// translation is logged instead of silently showing the key. Failures here never affect lookups.
    /// </summary>
    public interface ILocalizationMissingKeyObserver
    {
        /// <summary>Called the first time <paramref name="key"/> is missing while <paramref name="locale"/> is current.</summary>
        void KeyMissing(string key, string locale);
    }
}
