using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.Quality;

namespace UnityArchitect.Platforms.Unity.Quality
{
    [CreateAssetMenu(
        fileName = "QualityConfig",
        menuName = "Unity Architect/Quality/Config")]
    public sealed class QualityConfig : ScriptableObject
    {
        public const int MaximumTargetFrameRate = 360;
        public const int MaximumQualityLevelNameLength = 128;

        [SerializeField]
        private string defaultPresetId = "medium";

        [SerializeField]
        private List<UnityQualityPresetConfig> presets =
            new List<UnityQualityPresetConfig>
            {
                new UnityQualityPresetConfig("low", "Low", 30, true),
                new UnityQualityPresetConfig("medium", "Medium", 60, true),
                new UnityQualityPresetConfig("high", "High", 60, true)
            };

        public string DefaultPresetId => defaultPresetId;
        public IReadOnlyList<UnityQualityPresetConfig> Presets => presets;

        public void Validate()
        {
            string validDefaultId =
                QualityPresetIdValidator.Normalize(defaultPresetId);

            if (presets == null || presets.Count == 0)
            {
                throw new InvalidOperationException("Quality config requires at least one preset.");
            }

            HashSet<string> ids =
                new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool containsDefault = false;

            for (int index = 0; index < presets.Count; index++)
            {
                UnityQualityPresetConfig preset = presets[index];
                if (preset == null)
                {
                    throw new InvalidOperationException(
                        $"Quality preset at index {index} is missing.");
                }

                preset.Validate(index);
                string id = QualityPresetIdValidator.Normalize(preset.Id);
                if (!ids.Add(id))
                {
                    throw new InvalidOperationException(
                        $"Quality preset id '{id}' is duplicated.");
                }

                containsDefault |= string.Equals(id, validDefaultId, StringComparison.OrdinalIgnoreCase);
            }

            if (!containsDefault)
            {
                throw new InvalidOperationException(
                    $"Default quality preset '{validDefaultId}' is not " +
                    "present in the config.");
            }
        }

        internal UnityQualityPresetDefinition[] CreateDefinitions()
        {
            Validate();
            UnityQualityPresetDefinition[] result =
                new UnityQualityPresetDefinition[presets.Count];

            for (int index = 0; index < presets.Count; index++)
            {
                UnityQualityPresetConfig preset = presets[index];
                result[index] = new UnityQualityPresetDefinition(
                    QualityPresetIdValidator.Normalize(preset.Id),
                    preset.QualityLevelName.Trim(),
                    preset.TargetFrameRate,
                    preset.ApplyExpensiveChanges);
            }

            return result;
        }
    }
}
