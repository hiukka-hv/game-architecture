using System;
using UnityEngine;
using UnityArchitect.Systems.Quality;

namespace UnityArchitect.Platforms.Unity.Quality
{
    [Serializable]
    public sealed class UnityQualityPresetConfig
    {
        [SerializeField]
        private string id;

        [SerializeField]
        private string qualityLevelName;

        [Tooltip("Use -1 for the platform default or a positive frame rate.")]
        [SerializeField]
        private int targetFrameRate = -1;

        [SerializeField]
        private bool applyExpensiveChanges = true;

        public string Id => id;
        public string QualityLevelName => qualityLevelName;
        public int TargetFrameRate => targetFrameRate;
        public bool ApplyExpensiveChanges => applyExpensiveChanges;

        public UnityQualityPresetConfig(
            string id,
            string qualityLevelName,
            int targetFrameRate,
            bool applyExpensiveChanges)
        {
            this.id = id;
            this.qualityLevelName = qualityLevelName;
            this.targetFrameRate = targetFrameRate;
            this.applyExpensiveChanges = applyExpensiveChanges;
        }

        internal void Validate(int index)
        {
            QualityPresetIdValidator.Normalize(id);

            if (string.IsNullOrWhiteSpace(qualityLevelName))
            {
                throw new InvalidOperationException(
                    $"Quality preset at index {index} requires a Unity " +
                    "quality level name.");
            }

            if (qualityLevelName.Length > QualityConfig.MaximumQualityLevelNameLength)
            {
                throw new InvalidOperationException(
                    $"Quality level name at index {index} cannot exceed " +
                    $"{QualityConfig.MaximumQualityLevelNameLength} characters.");
            }

            if (targetFrameRate != -1 &&
                (targetFrameRate <= 0 ||
                 targetFrameRate > QualityConfig.MaximumTargetFrameRate))
            {
                throw new InvalidOperationException(
                    $"Quality preset '{id}' target frame rate must be -1 " +
                    "or between 1 and " +
                    $"{QualityConfig.MaximumTargetFrameRate}.");
            }
        }
    }
}
