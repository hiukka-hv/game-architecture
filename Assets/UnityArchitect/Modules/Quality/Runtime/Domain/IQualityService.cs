using System.Collections.Generic;

namespace UnityArchitect.Systems.Quality
{
    public interface IQualityService
    {
        string DefaultPresetId { get; }
        string CurrentPresetId { get; }
        IReadOnlyList<QualityPreset> Presets { get; }

        QualityApplyResult TryApply(string presetId);
    }
}
