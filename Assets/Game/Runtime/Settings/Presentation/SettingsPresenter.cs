using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;
using UnityArchitect.Systems.Quality;
using UnityArchitect.Systems.UINavigation;

namespace Game.Settings
{
    public sealed class SettingsPresenter : Presenter<ISettingsView>
    {
        private readonly GameSettings _settings;
        private readonly IGameSettingsPersistence _persistence;
        private readonly ILocalizationService _localization;
        private readonly IQualityService _quality;
        private readonly IUIPopupService _popupService;
        private readonly ILogService _logging;
        private readonly AsyncInteractionGate _interactionGate =
            new AsyncInteractionGate();
        private readonly CancellationTokenSource _lifetimeSource =
            new CancellationTokenSource();

        public SettingsPresenter(
            ISettingsView view,
            GameSettings settings,
            IGameSettingsPersistence persistence,
            ILocalizationService localization,
            IQualityService quality,
            IUIPopupService popupService,
            ILogService logging)
            : base(view)
        {
            _settings = settings
                ?? throw new ArgumentNullException(nameof(settings));
            _persistence = persistence
                ?? throw new ArgumentNullException(nameof(persistence));
            _localization = localization
                ?? throw new ArgumentNullException(nameof(localization));
            _quality = quality
                ?? throw new ArgumentNullException(nameof(quality));
            _popupService = popupService
                ?? throw new ArgumentNullException(nameof(popupService));
            _logging = logging
                ?.For<SettingsPresenter>()
                ?? throw new ArgumentNullException(nameof(logging));
        }

        protected override void OnInitialize()
        {
            View.SetSaveBusy(false);
            View.SetCloseBusy(false);
            View.SetControlsInteractable(true);
        }

        protected override void OnActivate()
        {
            View.MasterVolumeChanged += OnMasterVolumeChanged;
            View.MusicVolumeChanged += OnMusicVolumeChanged;
            View.SoundVolumeChanged += OnSoundVolumeChanged;
            View.VibrationChanged += OnVibrationChanged;
            View.LanguageSelected += OnLanguageSelected;
            View.NextQualityRequested += OnNextQualityRequested;
            View.ResetRequested += OnResetRequested;
            View.SaveRequested += OnSaveRequested;
            View.CloseRequested += OnCloseRequested;
            _settings.ChangedDetailed += OnSettingsChanged;
            _persistence.Changed += OnPersistenceChanged;
            _localization.LocaleChanged += OnLocaleChanged;

            View.SetSaveBusy(false);
            View.SetCloseBusy(false);
            View.SetControlsInteractable(true);
            View.SetLanguageOptions(CreateLanguageOptions());
            RefreshView();
        }

        protected override void OnDeactivate()
        {
            Unsubscribe();
        }

        protected override void OnDispose()
        {
            Unsubscribe();
            _lifetimeSource.Cancel();
            _lifetimeSource.Dispose();
            _interactionGate.Dispose();
            View.SetSaveBusy(false);
            View.SetCloseBusy(false);
        }

        private void Unsubscribe()
        {
            View.MasterVolumeChanged -= OnMasterVolumeChanged;
            View.MusicVolumeChanged -= OnMusicVolumeChanged;
            View.SoundVolumeChanged -= OnSoundVolumeChanged;
            View.VibrationChanged -= OnVibrationChanged;
            View.LanguageSelected -= OnLanguageSelected;
            View.NextQualityRequested -= OnNextQualityRequested;
            View.ResetRequested -= OnResetRequested;
            View.SaveRequested -= OnSaveRequested;
            View.CloseRequested -= OnCloseRequested;
            _settings.ChangedDetailed -= OnSettingsChanged;
            _persistence.Changed -= OnPersistenceChanged;
            _localization.LocaleChanged -= OnLocaleChanged;
        }

        private void OnMasterVolumeChanged(float value)
        {
            ExecuteSettingsChange(
                () => _settings.SetMasterVolume(value),
                "Changing master volume failed.");
        }

        private void OnMusicVolumeChanged(float value)
        {
            ExecuteSettingsChange(
                () => _settings.SetMusicVolume(value),
                "Changing music volume failed.");
        }

        private void OnSoundVolumeChanged(float value)
        {
            ExecuteSettingsChange(
                () => _settings.SetSoundVolume(value),
                "Changing sound volume failed.");
        }

        private void OnVibrationChanged(bool isEnabled)
        {
            ExecuteSettingsChange(
                () => _settings.SetVibrationEnabled(isEnabled),
                "Changing vibration failed.");
        }

        private void OnLanguageSelected(int index)
        {
            ExecuteSettingsChange(
                () => SelectLanguage(index),
                "Changing language failed.");
        }

        private void OnNextQualityRequested()
        {
            ExecuteSettingsChange(
                SelectNextQuality,
                "Changing quality failed.");
        }

        private void OnResetRequested()
        {
            ExecuteSettingsChange(
                _settings.ApplyDefaults,
                "Resetting Settings failed.");
        }

        private async void OnSaveRequested()
        {
            await RunInteractionAsync(
                true,
                token => _persistence.SaveNowAsync(token),
                "Saving Settings failed.");
        }

        private async void OnCloseRequested()
        {
            await RunInteractionAsync(
                false,
                async token =>
                {
                    bool dismissed =
                        await _popupService.DismissAsync(token);
                    if (!dismissed)
                    {
                        throw new InvalidOperationException(
                            "The Settings popup is not active.");
                    }
                },
                "Closing the Settings popup failed.");
        }

        private async Task RunInteractionAsync(
            bool isSave,
            Func<CancellationToken, Task> operation,
            string failureMessage)
        {
            if (!_interactionGate.TryEnter(out IDisposable lease))
            {
                return;
            }

            using (lease)
            {
                try
                {
                    View.SetControlsInteractable(false);
                    if (isSave)
                    {
                        View.SetSaveBusy(true);
                    }
                    else
                    {
                        View.SetCloseBusy(true);
                    }

                    await operation(_lifetimeSource.Token);
                }
                catch (OperationCanceledException)
                    when (_lifetimeSource.IsCancellationRequested)
                {
                }
                catch (Exception exception)
                {
                    _logging.Error(failureMessage, exception);
                }
                finally
                {
                    if (!IsDisposed)
                    {
                        if (isSave)
                        {
                            View.SetSaveBusy(false);
                        }
                        else
                        {
                            View.SetCloseBusy(false);
                        }

                        if (IsActive)
                        {
                            View.SetControlsInteractable(true);
                            RefreshPersistenceStatus();
                        }
                    }
                }
            }
        }

        private void ExecuteSettingsChange(
            Action operation,
            string failureMessage)
        {
            try
            {
                operation();
            }
            catch (Exception exception)
            {
                _logging.Error(failureMessage, exception);
                RefreshView();
            }
        }

        private void SelectLanguage(int index)
        {
            if (index < 0 || index >= _localization.AvailableLocales.Count)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(index),
                    index,
                    "Selected language index is outside the available locales.");
            }

            _settings.SetLanguageCode(
                _localization.AvailableLocales[index]);
        }

        private void SelectNextQuality()
        {
            if (_quality.Presets.Count == 0)
            {
                throw new InvalidOperationException(
                    "No quality preset is available.");
            }

            int currentIndex = FindQuality(_settings.QualityPresetId);
            string next = _quality.Presets[
                (currentIndex + 1) % _quality.Presets.Count].Id;
            _settings.SetQualityPresetId(next);
        }

        private int FindLocale(string locale)
        {
            for (int index = 0;
                 index < _localization.AvailableLocales.Count;
                 index++)
            {
                if (string.Equals(
                        _localization.AvailableLocales[index],
                        locale,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return index;
                }
            }

            return -1;
        }

        private int FindQuality(string presetId)
        {
            for (int index = 0; index < _quality.Presets.Count; index++)
            {
                if (string.Equals(
                        _quality.Presets[index].Id,
                        presetId,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return index;
                }
            }

            return -1;
        }

        private void OnSettingsChanged(GameSettingsChange changes)
        {
            RefreshView();
        }

        private void OnPersistenceChanged()
        {
            RefreshPersistenceStatus();
        }

        private void OnLocaleChanged(string locale)
        {
            RefreshView();
        }

        private void RefreshView()
        {
            View.SetMasterVolume(_settings.MasterVolume);
            View.SetMusicVolume(_settings.MusicVolume);
            View.SetSoundVolume(_settings.SoundVolume);
            View.SetVibration(_settings.VibrationEnabled);
            int languageIndex = FindLocale(_settings.LanguageCode);
            if (languageIndex < 0 &&
                _localization.AvailableLocales.Count > 0)
            {
                throw new InvalidOperationException(
                    $"Settings locale '{_settings.LanguageCode}' is not " +
                    "available in Localization.");
            }

            View.SetLanguageIndex(languageIndex);
            View.SetQualityValue(
                GetLocalizedValue(
                    $"ui.settings.quality.{_settings.QualityPresetId}",
                    _settings.QualityPresetId));
            RefreshPersistenceStatus();
        }

        private IReadOnlyList<string> CreateLanguageOptions()
        {
            List<string> options = new List<string>(
                _localization.AvailableLocales.Count);
            for (int index = 0;
                 index < _localization.AvailableLocales.Count;
                 index++)
            {
                string locale = _localization.AvailableLocales[index];
                options.Add(
                    GetLocalizedValue(
                        $"ui.language.{locale}",
                        locale));
            }

            return options;
        }

        private void RefreshPersistenceStatus()
        {
            string key;
            string fallback;

            switch (_persistence.State)
            {
                case GameSettingsPersistenceState.NotLoaded:
                    key = "ui.settings.status.not_loaded";
                    fallback = "Not loaded";
                    break;
                case GameSettingsPersistenceState.ReadOnlyNewerSchema:
                case GameSettingsPersistenceState.ReadOnlyMigrationMissing:
                    key = "ui.settings.status.read_only";
                    fallback = "Read only";
                    break;
                case GameSettingsPersistenceState.Failed:
                    key = "ui.settings.status.failed";
                    fallback = "Save failed";
                    break;
                default:
                    if (_persistence.IsDirty)
                    {
                        key = "ui.settings.status.unsaved";
                        fallback = "Unsaved changes";
                    }
                    else if (_persistence.LastSavedAtUtc.HasValue)
                    {
                        key = "ui.settings.status.saved";
                        fallback = "Saved";
                    }
                    else
                    {
                        key = "ui.settings.status.ready";
                        fallback = "Ready";
                    }

                    break;
            }

            View.SetSaveStatus(GetLocalizedValue(key, fallback));
        }

        private string GetLocalizedValue(string key, string fallback)
        {
            return _localization.Get(key, fallback);
        }
    }
}
