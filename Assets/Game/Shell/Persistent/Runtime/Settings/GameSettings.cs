using System;
using System.Collections.Generic;

namespace Game.Settings
{
    public sealed class GameSettings
    {
        private const float VolumeComparisonTolerance = 0.000001f;

        private readonly GameSettingsDefaults _defaults;

        public float MasterVolume { get; private set; }

        public float MusicVolume { get; private set; }

        public float SoundVolume { get; private set; }

        public bool VibrationEnabled { get; private set; }

        public string QualityPresetId { get; private set; }

        public string LanguageCode { get; private set; }

        internal Action ValidateChange { get; set; }

        public event Action Changed;
        public event Action<GameSettingsChange> ChangedDetailed;

        public GameSettings(
            GameSettingsDefaults defaults)
        {
            _defaults = defaults
                ?? throw new ArgumentNullException(nameof(defaults));

            _defaults.Validate();

            ApplyDefaults();
        }

        public void ApplyDefaults()
        {
            ApplyValues(
                GameSettingsValueValidator.NormalizeVolume(
                    _defaults.MasterVolume),
                GameSettingsValueValidator.NormalizeVolume(
                    _defaults.MusicVolume),
                GameSettingsValueValidator.NormalizeVolume(
                    _defaults.SoundVolume),
                _defaults.VibrationEnabled,
                GameSettingsValueValidator.NormalizeQualityPresetId(
                    _defaults.QualityPresetId),
                GameSettingsValueValidator.NormalizeLanguageCode(
                    _defaults.LanguageCode));
        }

        public void Apply(
            GameSettingsData data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            float masterVolume =
                GameSettingsValueValidator.NormalizeLoadedVolume(
                    data.MasterVolume,
                    _defaults.MasterVolume);
            float musicVolume =
                GameSettingsValueValidator.NormalizeLoadedVolume(
                    data.MusicVolume,
                    _defaults.MusicVolume);
            float soundVolume =
                GameSettingsValueValidator.NormalizeLoadedVolume(
                    data.SoundVolume,
                    _defaults.SoundVolume);
            string languageCode =
                GameSettingsValueValidator.NormalizeLoadedLanguageCode(
                    data.LanguageCode,
                    _defaults.LanguageCode);
            string qualityPresetId =
                GameSettingsValueValidator.NormalizeLoadedQualityPresetId(
                    data.QualityPresetId,
                    _defaults.QualityPresetId);

            ApplyValues(
                masterVolume,
                musicVolume,
                soundVolume,
                data.VibrationEnabled,
                qualityPresetId,
                languageCode);
        }

        public void SetMasterVolume(
            float value)
        {
            float normalizedValue =
                GameSettingsValueValidator.NormalizeVolume(value);

            if (ApproximatelyEqual(
                    MasterVolume,
                    normalizedValue))
            {
                return;
            }

            ValidateChange?.Invoke();

            MasterVolume =
                normalizedValue;

            NotifyChanged(GameSettingsChange.MasterVolume);
        }

        public void SetMusicVolume(
            float value)
        {
            float normalizedValue =
                GameSettingsValueValidator.NormalizeVolume(value);

            if (ApproximatelyEqual(
                    MusicVolume,
                    normalizedValue))
            {
                return;
            }

            ValidateChange?.Invoke();

            MusicVolume =
                normalizedValue;

            NotifyChanged(GameSettingsChange.MusicVolume);
        }

        public void SetSoundVolume(
            float value)
        {
            float normalizedValue =
                GameSettingsValueValidator.NormalizeVolume(value);

            if (ApproximatelyEqual(
                    SoundVolume,
                    normalizedValue))
            {
                return;
            }

            ValidateChange?.Invoke();

            SoundVolume =
                normalizedValue;

            NotifyChanged(GameSettingsChange.SoundVolume);
        }

        public void SetVibrationEnabled(
            bool enabled)
        {
            if (VibrationEnabled == enabled)
            {
                return;
            }

            ValidateChange?.Invoke();

            VibrationEnabled =
                enabled;

            NotifyChanged(GameSettingsChange.Vibration);
        }

        public void SetLanguageCode(
            string languageCode)
        {
            string validLanguageCode =
                GameSettingsValueValidator.NormalizeLanguageCode(
                    languageCode);

            if (string.Equals(
                    LanguageCode,
                    validLanguageCode,
                    StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            ValidateChange?.Invoke();

            LanguageCode =
                validLanguageCode;

            NotifyChanged(GameSettingsChange.Language);
        }

        public void SetQualityPresetId(string presetId)
        {
            string validPresetId =
                GameSettingsValueValidator.NormalizeQualityPresetId(
                    presetId);

            if (string.Equals(
                    QualityPresetId,
                    validPresetId,
                    StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            ValidateChange?.Invoke();

            QualityPresetId = validPresetId;
            NotifyChanged(GameSettingsChange.Quality);
        }

        public GameSettingsData CreateData()
        {
            return new GameSettingsData
            {
                MasterVolume =
                    MasterVolume,

                MusicVolume =
                    MusicVolume,

                SoundVolume =
                    SoundVolume,

                VibrationEnabled =
                    VibrationEnabled,

                QualityPresetId =
                    QualityPresetId,

                LanguageCode =
                    LanguageCode
            };
        }

        private void ApplyValues(
            float masterVolume,
            float musicVolume,
            float soundVolume,
            bool vibrationEnabled,
            string qualityPresetId,
            string languageCode)
        {
            GameSettingsChange changes = DetectChanges(
                masterVolume,
                musicVolume,
                soundVolume,
                vibrationEnabled,
                qualityPresetId,
                languageCode);

            if (changes == GameSettingsChange.None)
            {
                return;
            }

            ValidateChange?.Invoke();

            MasterVolume = masterVolume;
            MusicVolume = musicVolume;
            SoundVolume = soundVolume;
            VibrationEnabled = vibrationEnabled;
            QualityPresetId = qualityPresetId;
            LanguageCode = languageCode;

            NotifyChanged(changes);
        }

        private GameSettingsChange DetectChanges(
            float masterVolume,
            float musicVolume,
            float soundVolume,
            bool vibrationEnabled,
            string qualityPresetId,
            string languageCode)
        {
            GameSettingsChange changes = GameSettingsChange.None;

            if (!ApproximatelyEqual(MasterVolume, masterVolume))
            {
                changes |= GameSettingsChange.MasterVolume;
            }

            if (!ApproximatelyEqual(MusicVolume, musicVolume))
            {
                changes |= GameSettingsChange.MusicVolume;
            }

            if (!ApproximatelyEqual(SoundVolume, soundVolume))
            {
                changes |= GameSettingsChange.SoundVolume;
            }

            if (VibrationEnabled != vibrationEnabled)
            {
                changes |= GameSettingsChange.Vibration;
            }

            if (!string.Equals(
                    QualityPresetId,
                    qualityPresetId,
                    StringComparison.OrdinalIgnoreCase))
            {
                changes |= GameSettingsChange.Quality;
            }

            if (!string.Equals(
                    LanguageCode,
                    languageCode,
                    StringComparison.OrdinalIgnoreCase))
            {
                changes |= GameSettingsChange.Language;
            }

            return changes;
        }

        private static bool ApproximatelyEqual(
            float left,
            float right)
        {
            return Math.Abs(
                       left - right) <=
                   VolumeComparisonTolerance;
        }

        private void NotifyChanged(GameSettingsChange changes)
        {
            List<Exception> exceptions = null;
            Action<GameSettingsChange> detailed = ChangedDetailed;
            if (detailed != null)
            {
                Delegate[] handlers = detailed.GetInvocationList();
                for (int index = 0; index < handlers.Length; index++)
                {
                    try
                    {
                        ((Action<GameSettingsChange>)handlers[index])(changes);
                    }
                    catch (Exception exception)
                    {
                        AddException(ref exceptions, exception);
                    }
                }
            }

            Action changed = Changed;
            if (changed != null)
            {
                Delegate[] handlers = changed.GetInvocationList();
                for (int index = 0; index < handlers.Length; index++)
                {
                    try
                    {
                        ((Action)handlers[index])();
                    }
                    catch (Exception exception)
                    {
                        AddException(ref exceptions, exception);
                    }
                }
            }

            if (exceptions != null)
            {
                throw new AggregateException(
                    "One or more settings change handlers failed.",
                    exceptions);
            }
        }

        private static void AddException(
            ref List<Exception> exceptions,
            Exception exception)
        {
            if (exceptions == null)
            {
                exceptions = new List<Exception>();
            }

            exceptions.Add(exception);
        }
    }
}
