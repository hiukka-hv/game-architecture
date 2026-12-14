using UnityArchitect.Systems.Quality;

namespace UnityArchitect.Platforms.Unity.Quality
{
    internal readonly struct UnityQualityPresetDefinition
    {
        public string Id { get; }
        public string QualityLevelName { get; }
        public int TargetFrameRate { get; }
        public bool ApplyExpensiveChanges { get; }

        public UnityQualityPresetDefinition(
            string id,
            string qualityLevelName,
            int targetFrameRate,
            bool applyExpensiveChanges)
        {
            Id = id;
            QualityLevelName = qualityLevelName;
            TargetFrameRate = targetFrameRate;
            ApplyExpensiveChanges = applyExpensiveChanges;
        }
    }
}
