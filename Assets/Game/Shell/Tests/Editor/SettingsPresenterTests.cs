using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Game.Settings;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Quality;
using UnityArchitect.Systems.Save;
using UnityArchitect.Systems.UINavigation;

namespace Game.Tests
{
    public sealed class SettingsPresenterTests
    {
        private GameSettingsDefaults _defaults;

        [TearDown]
        public void TearDown()
        {
            if (_defaults != null)
            {
                UnityEngine.Object.DestroyImmediate(_defaults);
                _defaults = null;
            }
        }

        [Test]
        public void ViewEvents_WhenActive_UpdateSettingsAndSelectOptions()
        {
            GameSettings settings = CreateSettings();
            RecordingSettingsView view = new RecordingSettingsView();
            RecordingPersistence persistence = new RecordingPersistence();
            RecordingLocalization localization =
                new RecordingLocalization("en", "vi");
            RecordingQuality quality =
                new RecordingQuality("low", "medium", "high");
            SettingsPresenter presenter = CreatePresenter(
                view,
                settings,
                persistence,
                localization,
                quality,
                new RecordingPopupService(),
                new RecordingLogService());

            presenter.Initialize();
            presenter.Activate();

            Assert.That(view.MasterVolume, Is.EqualTo(0.8f));
            Assert.That(
                view.LanguageOptions,
                Is.EqualTo(new[] { "English", "Vietnamese" }));
            Assert.That(view.LanguageIndex, Is.EqualTo(0));
            Assert.That(view.QualityValue, Does.Contain("medium"));

            view.ChangeMasterVolume(0.25f);
            view.ChangeMusicVolume(0.35f);
            view.ChangeSoundVolume(0.45f);
            view.ChangeVibration(false);
            view.SelectLanguage(1);
            view.RequestNextQuality();

            Assert.That(settings.MasterVolume, Is.EqualTo(0.25f));
            Assert.That(settings.MusicVolume, Is.EqualTo(0.35f));
            Assert.That(settings.SoundVolume, Is.EqualTo(0.45f));
            Assert.That(settings.VibrationEnabled, Is.False);
            Assert.That(settings.LanguageCode, Is.EqualTo("vi"));
            Assert.That(settings.QualityPresetId, Is.EqualTo("high"));

            view.RequestReset();

            Assert.That(settings.MasterVolume, Is.EqualTo(0.8f));
            Assert.That(settings.MusicVolume, Is.EqualTo(0.7f));
            Assert.That(settings.SoundVolume, Is.EqualTo(0.6f));
            Assert.That(settings.VibrationEnabled, Is.True);
            Assert.That(settings.LanguageCode, Is.EqualTo("en"));
            Assert.That(settings.QualityPresetId, Is.EqualTo("medium"));

            presenter.Deactivate();
            view.ChangeMasterVolume(0.1f);
            Assert.That(settings.MasterVolume, Is.EqualTo(0.8f));
            presenter.Dispose();
        }

        [Test]
        public async Task SaveAndClose_WhenRepeated_SerializeAndRestoreState()
        {
            GameSettings settings = CreateSettings();
            RecordingSettingsView view = new RecordingSettingsView();
            RecordingPersistence persistence = new RecordingPersistence
            {
                DelayOperations = true
            };
            RecordingPopupService popups = new RecordingPopupService();
            SettingsPresenter presenter = CreatePresenter(
                view,
                settings,
                persistence,
                new RecordingLocalization("en", "vi"),
                new RecordingQuality("low", "medium", "high"),
                popups,
                new RecordingLogService());

            presenter.Initialize();
            presenter.Activate();
            view.RequestSave();
            view.RequestSave();

            Assert.That(persistence.SaveCount, Is.EqualTo(1));
            Assert.That(view.SaveBusy, Is.True);
            Assert.That(view.ControlsInteractable, Is.False);

            persistence.CompleteSave();
            await WaitUntilAsync(() => !view.SaveBusy);

            view.RequestClose();
            await WaitUntilAsync(() => popups.DismissCount == 1);

            Assert.That(view.ControlsInteractable, Is.True);
            presenter.Dispose();
        }

        [Test]
        public async Task Save_WhenPersistenceFails_LogsAndRestoresInteraction()
        {
            RecordingSettingsView view = new RecordingSettingsView();
            RecordingPersistence persistence = new RecordingPersistence
            {
                SaveException = new InvalidOperationException("failed")
            };
            RecordingLogService logging = new RecordingLogService();
            SettingsPresenter presenter = CreatePresenter(
                view,
                CreateSettings(),
                persistence,
                new RecordingLocalization("en"),
                new RecordingQuality("medium"),
                new RecordingPopupService(),
                logging);

            presenter.Initialize();
            presenter.Activate();
            view.RequestSave();

            await WaitUntilAsync(() => !view.SaveBusy);

            Assert.That(logging.ErrorCount, Is.EqualTo(1));
            Assert.That(view.ControlsInteractable, Is.True);
            presenter.Dispose();
        }

        [Test]
        public void Selection_WhenOptionsAreEmpty_LogsAndPreservesSettings()
        {
            GameSettings settings = CreateSettings();
            RecordingSettingsView view = new RecordingSettingsView();
            RecordingLogService logging = new RecordingLogService();
            SettingsPresenter presenter = CreatePresenter(
                view,
                settings,
                new RecordingPersistence(),
                new RecordingLocalization(),
                new RecordingQuality(),
                new RecordingPopupService(),
                logging);

            presenter.Initialize();
            presenter.Activate();
            view.SelectLanguage(0);
            view.RequestNextQuality();

            Assert.That(settings.LanguageCode, Is.EqualTo("en"));
            Assert.That(settings.QualityPresetId, Is.EqualTo("medium"));
            Assert.That(logging.ErrorCount, Is.EqualTo(2));
            Assert.That(view.ControlsInteractable, Is.True);
            presenter.Dispose();
        }

        [Test]
        public async Task Close_WhenPopupIsNotActive_LogsAndRestoresInteraction()
        {
            RecordingSettingsView view = new RecordingSettingsView();
            RecordingLogService logging = new RecordingLogService();
            RecordingPopupService popups = new RecordingPopupService
            {
                DismissResult = false
            };
            SettingsPresenter presenter = CreatePresenter(
                view,
                CreateSettings(),
                new RecordingPersistence(),
                new RecordingLocalization("en"),
                new RecordingQuality("medium"),
                popups,
                logging);

            presenter.Initialize();
            presenter.Activate();
            view.RequestClose();

            await WaitUntilAsync(() => !view.CloseBusy);

            Assert.That(popups.DismissCount, Is.EqualTo(1));
            Assert.That(logging.ErrorCount, Is.EqualTo(1));
            Assert.That(view.ControlsInteractable, Is.True);
            presenter.Dispose();
        }

        [Test]
        public async Task Dispose_DuringSave_CancelsWithoutError()
        {
            RecordingSettingsView view = new RecordingSettingsView();
            RecordingPersistence persistence = new RecordingPersistence
            {
                DelayOperations = true
            };
            RecordingLogService logging = new RecordingLogService();
            SettingsPresenter presenter = CreatePresenter(
                view,
                CreateSettings(),
                persistence,
                new RecordingLocalization("en"),
                new RecordingQuality("medium"),
                new RecordingPopupService(),
                logging);

            presenter.Initialize();
            presenter.Activate();
            view.RequestSave();

            Assert.That(view.SaveBusy, Is.True);
            presenter.Dispose();

            await WaitUntilAsync(() => persistence.WasCanceled);

            Assert.That(view.SaveBusy, Is.False);
            Assert.That(logging.ErrorCount, Is.Zero);
        }

        private SettingsPresenter CreatePresenter(
            ISettingsView view,
            GameSettings settings,
            IGameSettingsPersistence persistence,
            ILocalizationService localization,
            IQualityService quality,
            IUIPopupService popups,
            ILogService logging)
        {
            return new SettingsPresenter(
                view,
                settings,
                persistence,
                localization,
                quality,
                popups,
                logging);
        }

        private GameSettings CreateSettings()
        {
            _defaults = ScriptableObject.CreateInstance<GameSettingsDefaults>();
            SerializedObject serialized = new SerializedObject(_defaults);
            serialized.FindProperty("masterVolume").floatValue = 0.8f;
            serialized.FindProperty("musicVolume").floatValue = 0.7f;
            serialized.FindProperty("soundVolume").floatValue = 0.6f;
            serialized.FindProperty("vibrationEnabled").boolValue = true;
            serialized.FindProperty("qualityPresetId").stringValue = "medium";
            serialized.FindProperty("languageCode").stringValue = "en";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return new GameSettings(_defaults);
        }

        private static async Task WaitUntilAsync(Func<bool> predicate)
        {
            for (int index = 0; index < 100 && !predicate(); index++)
            {
                await Task.Yield();
            }

            Assert.That(predicate(), Is.True);
        }

        private sealed class RecordingSettingsView : ISettingsView
        {
            public event Action<float> MasterVolumeChanged;
            public event Action<float> MusicVolumeChanged;
            public event Action<float> SoundVolumeChanged;
            public event Action<bool> VibrationChanged;
            public event Action<int> LanguageSelected;
            public event Action NextQualityRequested;
            public event Action ResetRequested;
            public event Action SaveRequested;
            public event Action CloseRequested;

            public float MasterVolume { get; private set; }
            public float MusicVolume { get; private set; }
            public float SoundVolume { get; private set; }
            public bool Vibration { get; private set; }
            public IReadOnlyList<string> LanguageOptions { get; private set; } =
                Array.Empty<string>();
            public int LanguageIndex { get; private set; } = -1;
            public string QualityValue { get; private set; }
            public string SaveStatus { get; private set; }
            public bool ControlsInteractable { get; private set; }
            public bool SaveBusy { get; private set; }
            public bool CloseBusy { get; private set; }

            public void SetMasterVolume(float value) => MasterVolume = value;
            public void SetMusicVolume(float value) => MusicVolume = value;
            public void SetSoundVolume(float value) => SoundVolume = value;
            public void SetVibration(bool value) => Vibration = value;
            public void SetLanguageOptions(IReadOnlyList<string> options) =>
                LanguageOptions = options;
            public void SetLanguageIndex(int index) =>
                LanguageIndex = index;
            public void SetQualityValue(string value) => QualityValue = value;
            public void SetSaveStatus(string value) => SaveStatus = value;
            public void SetControlsInteractable(bool value) =>
                ControlsInteractable = value;
            public void SetSaveBusy(bool value) => SaveBusy = value;
            public void SetCloseBusy(bool value) => CloseBusy = value;

            public void ChangeMasterVolume(float value) =>
                MasterVolumeChanged?.Invoke(value);
            public void ChangeMusicVolume(float value) =>
                MusicVolumeChanged?.Invoke(value);
            public void ChangeSoundVolume(float value) =>
                SoundVolumeChanged?.Invoke(value);
            public void ChangeVibration(bool value) =>
                VibrationChanged?.Invoke(value);
            public void SelectLanguage(int index) =>
                LanguageSelected?.Invoke(index);
            public void RequestNextQuality() =>
                NextQualityRequested?.Invoke();
            public void RequestReset() => ResetRequested?.Invoke();
            public void RequestSave() => SaveRequested?.Invoke();
            public void RequestClose() => CloseRequested?.Invoke();
        }

        private sealed class RecordingPersistence : IGameSettingsPersistence
        {
            public string SaveKey => "settings";
            private TaskCompletionSource<bool> _saveSource;

            public event Action Changed;

            public bool DelayOperations { get; set; }
            public Exception SaveException { get; set; }
            public int SaveCount { get; private set; }
            public bool WasCanceled { get; private set; }
            public GameSettingsPersistenceState State =>
                GameSettingsPersistenceState.Ready;
            public VersionedSaveLoadStatus? LastLoadStatus =>
                VersionedSaveLoadStatus.Succeeded;
            public bool IsDirty { get; private set; }
            public bool CanWrite => true;
            public DateTimeOffset? LastSavedAtUtc { get; private set; }
            public string LastError => SaveException?.Message ?? string.Empty;

            public Task<VersionedSaveLoadStatus> LoadAsync(
                string key,
                CancellationToken cancellationToken = default)
            {
                return Task.FromResult(VersionedSaveLoadStatus.Succeeded);
            }

            public Task SaveNowAsync(
                CancellationToken cancellationToken = default)
            {
                SaveCount++;
                if (SaveException != null)
                {
                    return Task.FromException(SaveException);
                }

                if (!DelayOperations)
                {
                    LastSavedAtUtc = DateTimeOffset.UtcNow;
                    Changed?.Invoke();
                    return Task.CompletedTask;
                }

                _saveSource = new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                cancellationToken.Register(
                    () =>
                    {
                        WasCanceled = true;
                        _saveSource.TrySetCanceled(cancellationToken);
                    });
                return _saveSource.Task;
            }

            public Task FlushAsync(
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }

            public void CompleteSave()
            {
                LastSavedAtUtc = DateTimeOffset.UtcNow;
                _saveSource.TrySetResult(true);
                Changed?.Invoke();
            }
        }

        private sealed class RecordingLocalization : ILocalizationService
        {
            private readonly List<string> _locales;

            public string CurrentLocale { get; private set; }
            public string FallbackLocale =>
                _locales.Count > 0 ? _locales[0] : string.Empty;
            public IReadOnlyList<string> AvailableLocales => _locales;

            public event Action<string> LocaleChanged;

            public RecordingLocalization(params string[] locales)
            {
                _locales = new List<string>(locales);
                CurrentLocale = FallbackLocale;
            }

            public void SetLocale(string locale)
            {
                CurrentLocale = locale;
                LocaleChanged?.Invoke(locale);
            }

            public bool TryGet(string key, out string value)
            {
                value = $"localized:{key}";
                return true;
            }

            public string Get(string key, string fallback = null)
            {
                switch (key)
                {
                    case "ui.language.en":
                        return "English";
                    case "ui.language.vi":
                        return "Vietnamese";
                    case "ui.language.zh-CN":
                        return "Chinese (Simplified)";
                    case "ui.language.ja":
                        return "Japanese";
                    case "ui.language.ko":
                        return "Korean";
                }

                return $"localized:{key}";
            }

            public string Format(string key, params object[] arguments)
            {
                return Get(key);
            }
        }

        private sealed class RecordingQuality : IQualityService
        {
            private readonly List<QualityPreset> _presets =
                new List<QualityPreset>();

            public string DefaultPresetId =>
                _presets.Count > 0 ? _presets[0].Id : string.Empty;
            public string CurrentPresetId { get; private set; }
            public IReadOnlyList<QualityPreset> Presets => _presets;

            public RecordingQuality(params string[] presets)
            {
                for (int index = 0; index < presets.Length; index++)
                {
                    _presets.Add(new QualityPreset(presets[index], 60));
                }

                CurrentPresetId = DefaultPresetId;
            }

            public QualityApplyResult TryApply(string presetId)
            {
                CurrentPresetId = presetId;
                return QualityApplyResult.Applied;
            }
        }

        private sealed class RecordingPopupService : IUIPopupService
        {
            public bool DismissResult { get; set; } = true;
            public int DismissCount { get; private set; }
            public string CurrentRoute => "settings";
            public int Depth => 1;
            public int QueuedCount => 0;
            public bool IsNavigating => false;

            public event Action Changed;

            public Task PresentAsync(
                UINavigationRequest request,
                UIPopupPresentationMode mode =
                    UIPopupPresentationMode.Enqueue,
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }

            public Task<bool> DismissAsync(string route, CancellationToken cancellationToken = default)
            {
                return DismissAsync(cancellationToken);
            }

            public Task<bool> DismissAsync(
                CancellationToken cancellationToken = default)
            {
                DismissCount++;
                Changed?.Invoke();
                return Task.FromResult(DismissResult);
            }

            public Task DismissAllAsync(
                bool clearQueue = true,
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }

            public UINavigationSnapshot GetSnapshot() => default;
        }

        private sealed class RecordingLogService : ILogService
        {
            public int ErrorCount { get; private set; }

            public ILogService ForSource(string source) => this;
            public bool IsEnabled(LogLevel level) => true;

            public void Log(LogLevel level, string message)
            {
                if (level >= LogLevel.Error)
                {
                    ErrorCount++;
                }
            }

            public void Log(
                LogLevel level,
                string message,
                Exception exception)
            {
                Log(level, message);
            }
        }
    }
}
