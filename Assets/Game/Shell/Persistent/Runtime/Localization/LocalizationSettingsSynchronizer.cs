using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Settings;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;

namespace Game.Persistent
{
    internal sealed class LocalizationSettingsSynchronizer :
        ISceneServiceLifetime
    {
        private readonly GameSettings _settings;
        private readonly ILocalizationService _localization;
        private readonly ILogService _logging;
        private bool _initialized;

        public LocalizationSettingsSynchronizer(
            GameSettings settings,
            ILocalizationService localization,
            ILogService logging)
        {
            _settings = settings
                ?? throw new ArgumentNullException(nameof(settings));
            _localization = localization
                ?? throw new ArgumentNullException(nameof(localization));
            _logging = logging
                ?.ForSource("Localization")
                ?? throw new ArgumentNullException(nameof(logging));
        }

        public UniTask InitializeAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (_initialized)
            {
                return UniTask.CompletedTask;
            }

            ApplySettings();
            _settings.ChangedDetailed += OnSettingsChanged;
            _initialized = true;
            return UniTask.CompletedTask;
        }

        public UniTask ShutdownAsync(
            CancellationToken cancellationToken = default)
        {
            if (_initialized)
            {
                _settings.ChangedDetailed -= OnSettingsChanged;
                _initialized = false;
            }

            return UniTask.CompletedTask;
        }

        private void OnSettingsChanged(GameSettingsChange changes)
        {
            if ((changes & GameSettingsChange.Language) != 0)
            {
                ApplySettings();
            }
        }

        private void ApplySettings()
        {
            for (int index = 0;
                 index < _localization.AvailableLocales.Count;
                 index++)
            {
                string locale = _localization.AvailableLocales[index];

                if (!string.Equals(
                        locale,
                        _settings.LanguageCode,
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                _localization.SetLocale(locale);
                return;
            }

            string fallbackLocale = _localization.FallbackLocale;

            _logging.Warning(
                $"Settings locale '{_settings.LanguageCode}' is not " +
                $"available; falling back to '{fallbackLocale}'.");

            _settings.SetLanguageCode(fallbackLocale);
            _localization.SetLocale(fallbackLocale);
        }
    }
}
