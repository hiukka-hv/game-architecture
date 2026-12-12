using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Settings;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Quality;

namespace Game.Persistent
{
    internal sealed class QualitySettingsSynchronizer :
        ISceneServiceLifetime
    {
        private readonly GameSettings _settings;
        private readonly IQualityService _quality;
        private bool _initialized;
        private bool _activated;
        private bool _applying;

        public QualitySettingsSynchronizer(
            GameSettings settings,
            IQualityService quality)
        {
            _settings = settings
                ?? throw new ArgumentNullException(nameof(settings));
            _quality = quality
                ?? throw new ArgumentNullException(nameof(quality));
        }

        public UniTask InitializeAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (_initialized)
            {
                return UniTask.CompletedTask;
            }

            _settings.ChangedDetailed += OnSettingsChanged;
            _initialized = true;
            return UniTask.CompletedTask;
        }

        public QualityApplyResult Activate(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!_initialized)
            {
                throw new InvalidOperationException(
                    "Quality settings cannot be activated before the " +
                    "persistent service lifetime is initialized.");
            }

            if (_activated)
            {
                return QualityApplyResult.Unchanged;
            }

            QualityApplyResult result = ApplyCurrentOrFallback();
            _activated = true;
            return result;
        }

        public UniTask ShutdownAsync(
            CancellationToken cancellationToken = default)
        {
            if (!_initialized)
            {
                return UniTask.CompletedTask;
            }

            _settings.ChangedDetailed -= OnSettingsChanged;
            _activated = false;
            _initialized = false;
            return UniTask.CompletedTask;
        }

        private void OnSettingsChanged(GameSettingsChange changes)
        {
            if (_activated &&
                !_applying &&
                (changes & GameSettingsChange.Quality) != 0)
            {
                ApplyCurrentOrFallback();
            }
        }

        private QualityApplyResult ApplyCurrentOrFallback()
        {
            _applying = true;

            try
            {
                QualityApplyResult result =
                    _quality.TryApply(_settings.QualityPresetId);

                if (result == QualityApplyResult.PresetNotFound)
                {
                    string fallback = _quality.DefaultPresetId;
                    result = _quality.TryApply(fallback);
                    EnsureApplied(result, fallback);

                    if (!string.Equals(
                            _settings.QualityPresetId,
                            fallback,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        _settings.SetQualityPresetId(fallback);
                    }

                    return result;
                }

                EnsureApplied(result, _settings.QualityPresetId);
                return result;
            }
            finally
            {
                _applying = false;
            }
        }

        private static void EnsureApplied(
            QualityApplyResult result,
            string presetId)
        {
            if (result == QualityApplyResult.Applied ||
                result == QualityApplyResult.Unchanged)
            {
                return;
            }

            throw new InvalidOperationException(
                $"Quality preset '{presetId}' could not be applied: " +
                $"{result}.");
        }
    }
}
