using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Quality;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Quality
{
    internal sealed class UnityQualityProvider : IQualityProvider
    {
        private readonly IMainThreadDispatcher _mainThread;
        private readonly ILogService _log;
        private readonly Dictionary<string, PresetBinding> _bindings;
        private readonly IReadOnlyList<QualityPreset> _presets;
        private string _currentPresetId;

        public string DefaultPresetId { get; }
        public string CurrentPresetId => _currentPresetId;
        public IReadOnlyList<QualityPreset> Presets => _presets;

        /// <param name="log">Optional; failures fall back to the Unity console when absent.</param>
        public UnityQualityProvider(IMainThreadDispatcher mainThread, QualityConfig config, ILogService log = null)
        {
            _log = log?.ForSource("Quality");
            _mainThread = mainThread
                ?? throw new ArgumentNullException(nameof(mainThread));

            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (!_mainThread.IsMainThread)
            {
                throw new InvalidOperationException(
                    "The Unity quality provider must be created on the " +
                    "main thread.");
            }

            DefaultPresetId =
                QualityPresetIdValidator.Normalize(config.DefaultPresetId);

            UnityQualityPresetDefinition[] definitions =
                config.CreateDefinitions();
            string[] qualityNames = QualitySettings.names;
            _bindings = new Dictionary<string, PresetBinding>(definitions.Length, StringComparer.OrdinalIgnoreCase);
            List<QualityPreset> available =
                new List<QualityPreset>(definitions.Length);

            for (int index = 0; index < definitions.Length; index++)
            {
                UnityQualityPresetDefinition definition = definitions[index];
                int qualityLevel = FindQualityLevel(qualityNames, definition.QualityLevelName);
                if (qualityLevel < 0)
                {
                    continue;
                }

                _bindings.Add(definition.Id, new PresetBinding(definition, qualityLevel));
                available.Add(new QualityPreset( definition.Id, definition.TargetFrameRate));
            }

            if (!_bindings.ContainsKey(DefaultPresetId))
            {
                throw new InvalidOperationException(
                    $"Default quality preset '{DefaultPresetId}' maps to " +
                    "a Unity quality level that is unavailable in this " +
                    "platform build.");
            }

            _presets = available.AsReadOnly();
            _currentPresetId = FindCurrentPresetId();
        }

        public QualityApplyResult TryApply(string presetId)
        {
            if (!_mainThread.IsMainThread)
            {
                return QualityApplyResult.WrongThread;
            }

            if (!_bindings.TryGetValue(presetId, out PresetBinding binding))
            {
                return QualityApplyResult.PresetNotFound;
            }

            int previousQualityLevel = QualitySettings.GetQualityLevel();
            int previousTargetFrameRate = Application.targetFrameRate;
            bool qualityChanged =
                previousQualityLevel != binding.QualityLevel;
            bool frameRateChanged =
                previousTargetFrameRate != binding.TargetFrameRate;

            if (!qualityChanged && !frameRateChanged)
            {
                _currentPresetId = binding.Id;
                return QualityApplyResult.Unchanged;
            }

            try
            {
                if (frameRateChanged)
                {
                    Application.targetFrameRate = binding.TargetFrameRate;
                }

                if (qualityChanged)
                {
                    QualitySettings.SetQualityLevel(binding.QualityLevel, binding.ApplyExpensiveChanges);
                }

                _currentPresetId = binding.Id;
                return QualityApplyResult.Applied;
            }
            catch (Exception exception)
            {
                ReportFailure("Applying a quality preset failed.", exception);
                TryRestore(previousQualityLevel, previousTargetFrameRate, qualityChanged, frameRateChanged);
                return QualityApplyResult.Failed;
            }
        }

        private string FindCurrentPresetId()
        {
            int qualityLevel = QualitySettings.GetQualityLevel();
            int targetFrameRate = Application.targetFrameRate;

            foreach (KeyValuePair<string, PresetBinding> pair in _bindings)
            {
                PresetBinding binding = pair.Value;
                if (binding.QualityLevel == qualityLevel &&
                    binding.TargetFrameRate == targetFrameRate)
                {
                    return binding.Id;
                }
            }

            return string.Empty;
        }

        private static int FindQualityLevel(string[] qualityNames, string qualityLevelName)
        {
            for (int index = 0; index < qualityNames.Length; index++)
            {
                if (string.Equals(qualityNames[index], qualityLevelName, StringComparison.OrdinalIgnoreCase))
                {
                    return index;
                }
            }

            return -1;
        }

        private void ReportFailure(string message, Exception exception)
        {
            if (_log != null)
            {
                _log.Error(message, exception);
                return;
            }

            Debug.LogException(exception);
        }

        private void TryRestore(
            int qualityLevel,
            int targetFrameRate,
            bool restoreQuality,
            bool restoreFrameRate)
        {
            try
            {
                if (restoreQuality)
                {
                    QualitySettings.SetQualityLevel(qualityLevel, true);
                }

                if (restoreFrameRate)
                {
                    Application.targetFrameRate = targetFrameRate;
                }
            }
            catch (Exception exception)
            {
                ReportFailure("Restoring the previous quality settings failed.", exception);
            }
        }

        private readonly struct PresetBinding
        {
            public string Id { get; }
            public int QualityLevel { get; }
            public int TargetFrameRate { get; }
            public bool ApplyExpensiveChanges { get; }

            public PresetBinding(UnityQualityPresetDefinition definition, int qualityLevel)
            {
                Id = definition.Id;
                QualityLevel = qualityLevel;
                TargetFrameRate = definition.TargetFrameRate;
                ApplyExpensiveChanges = definition.ApplyExpensiveChanges;
            }
        }
    }
}
