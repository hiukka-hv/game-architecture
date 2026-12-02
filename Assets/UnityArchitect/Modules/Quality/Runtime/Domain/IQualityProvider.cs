using System.Collections.Generic;


namespace UnityArchitect.Systems.Quality
{
    /// <summary>
    /// Reads and applies quality presets. Applying must happen on the Unity main thread.
    /// </summary>
    public interface IQualityProvider
    {
        /// <summary>Gets the id of the preset used when nothing else is selected.</summary>
        string DefaultPresetId { get; }

        /// <summary>Gets the id of the preset matching the current engine settings, or empty when none matches.</summary>
        string CurrentPresetId { get; }

        /// <summary>Gets the presets available in this build.</summary>
        IReadOnlyList<QualityPreset> Presets { get; }

        /// <summary>Applies the preset with the given id.</summary>
        QualityApplyResult TryApply(string presetId);
    }
}
