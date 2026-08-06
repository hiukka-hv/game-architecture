using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Settings;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Quality;

namespace Game.Debugging
{
    internal sealed class SettingsDebugPageProvider : IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;

        public string Id => "settings";
        public string DisplayName => "Settings";
        public int Order => 18;

        public SettingsDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("Runtime Values")
                .Slider(
                    "Master Volume",
                    0f,
                    1f,
                    () => Settings().MasterVolume,
                    value => Settings().SetMasterVolume(value))
                .Slider(
                    "Music Volume",
                    0f,
                    1f,
                    () => Settings().MusicVolume,
                    value => Settings().SetMusicVolume(value))
                .Slider(
                    "Sound Volume",
                    0f,
                    1f,
                    () => Settings().SoundVolume,
                    value => Settings().SetSoundVolume(value))
                .Toggle(
                    "Vibration",
                    () => Settings().VibrationEnabled,
                    SetVibrationAsync)
                .Value("Language", () => Settings().LanguageCode)
                .Value("Available Languages", GetAvailableLanguages)
                .Button("Next Language", SelectNextLanguageAsync)
                .Button("Reset Runtime Defaults", ResetDefaultsAsync, true)
                .Header("Quality")
                .Value("Saved Preset", () => Settings().QualityPresetId)
                .Value("Active Preset", GetActiveQualityPreset)
                .Value("Available Presets", GetAvailableQualityPresets)
                .Button("Next Quality Preset", SelectNextQualityAsync)
                .Header("Persistence")
                .Value("State", GetPersistenceState)
                .Value("Dirty / Writable", GetPersistenceFlags)
                .Value("Last Saved UTC", GetLastSavedAt)
                .Value("Last Error", GetLastError)
                .Button("Save Now", SaveNowAsync)
                .Button("Flush", FlushAsync)
                .Build();
        }

        private GameSettings Settings() =>
            _services.Get<GameSettings>();

        private IGameSettingsPersistence Persistence() =>
            _services.Get<IGameSettingsPersistence>();

        private Task SetVibrationAsync(
            bool enabled,
            CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Settings().SetVibrationEnabled(enabled);
            return Task.CompletedTask;
        }

        private string GetAvailableLanguages()
        {
            ILocalizationService localization =
                _services.TryGet<ILocalizationService>();
            return localization == null
                ? "Unavailable"
                : string.Join(", ", localization.AvailableLocales);
        }

        private Task SelectNextLanguageAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            ILocalizationService localization =
                _services.Get<ILocalizationService>();
            if (localization.AvailableLocales.Count == 0)
            {
                throw new InvalidOperationException(
                    "No localization locales are registered.");
            }

            int current = -1;
            for (int index = 0;
                 index < localization.AvailableLocales.Count;
                 index++)
            {
                if (string.Equals(
                        localization.AvailableLocales[index],
                        Settings().LanguageCode,
                        StringComparison.OrdinalIgnoreCase))
                {
                    current = index;
                    break;
                }
            }

            string next = localization.AvailableLocales[
                (current + 1) % localization.AvailableLocales.Count];
            Settings().SetLanguageCode(next);
            return Task.CompletedTask;
        }

        private string GetActiveQualityPreset()
        {
            IQualityService quality =
                _services.TryGet<IQualityService>();
            return quality == null ||
                   string.IsNullOrWhiteSpace(quality.CurrentPresetId)
                ? "Unavailable"
                : quality.CurrentPresetId;
        }

        private string GetAvailableQualityPresets()
        {
            IQualityService quality =
                _services.TryGet<IQualityService>();
            if (quality == null)
            {
                return "Unavailable";
            }

            string result = string.Empty;
            for (int index = 0; index < quality.Presets.Count; index++)
            {
                if (index > 0)
                {
                    result += ", ";
                }

                result += quality.Presets[index].Id;
            }

            return string.IsNullOrEmpty(result) ? "None" : result;
        }

        private Task SelectNextQualityAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            IQualityService quality =
                _services.Get<IQualityService>();
            if (quality.Presets.Count == 0)
            {
                throw new InvalidOperationException(
                    "No quality presets are available for this platform.");
            }

            int current = -1;
            for (int index = 0; index < quality.Presets.Count; index++)
            {
                if (string.Equals(
                        quality.Presets[index].Id,
                        Settings().QualityPresetId,
                        StringComparison.OrdinalIgnoreCase))
                {
                    current = index;
                    break;
                }
            }

            string next = quality.Presets[
                (current + 1) % quality.Presets.Count].Id;
            Settings().SetQualityPresetId(next);
            return Task.CompletedTask;
        }

        private Task ResetDefaultsAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Settings().ApplyDefaults();
            return Task.CompletedTask;
        }

        private string GetPersistenceState()
        {
            IGameSettingsPersistence persistence = Persistence();
            return $"{persistence.State} / " +
                   $"{persistence.LastLoadStatus?.ToString() ?? "Not loaded"}";
        }

        private string GetPersistenceFlags()
        {
            IGameSettingsPersistence persistence = Persistence();
            return $"{persistence.IsDirty} / {persistence.CanWrite}";
        }

        private string GetLastSavedAt()
        {
            DateTimeOffset? value = Persistence().LastSavedAtUtc;
            return value.HasValue ? value.Value.ToString("O") : "Never";
        }

        private string GetLastError()
        {
            string error = Persistence().LastError;
            return string.IsNullOrWhiteSpace(error)
                ? "None"
                : error.Split('\n')[0].TrimEnd('\r');
        }

        private Task SaveNowAsync(CancellationToken token)
        {
            return Persistence().SaveNowAsync(token);
        }

        private Task FlushAsync(CancellationToken token)
        {
            return Persistence().FlushAsync(token);
        }
    }

}
