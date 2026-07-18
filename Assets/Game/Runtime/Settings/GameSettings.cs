using System;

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

        public string LanguageCode { get; private set; }

        public event Action Changed;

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
            MasterVolume =
                NormalizeVolume(
                    _defaults.MasterVolume);

            MusicVolume =
                NormalizeVolume(
                    _defaults.MusicVolume);

            SoundVolume =
                NormalizeVolume(
                    _defaults.SoundVolume);

            VibrationEnabled =
                _defaults.VibrationEnabled;

            LanguageCode =
                ValidateLanguageCode(
                    _defaults.LanguageCode);

            Changed?.Invoke();
        }

        public void Apply(
            GameSettingsData data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            MasterVolume =
                NormalizeLoadedVolume(
                    data.MasterVolume,
                    _defaults.MasterVolume);

            MusicVolume =
                NormalizeLoadedVolume(
                    data.MusicVolume,
                    _defaults.MusicVolume);

            SoundVolume =
                NormalizeLoadedVolume(
                    data.SoundVolume,
                    _defaults.SoundVolume);

            VibrationEnabled =
                data.VibrationEnabled;

            LanguageCode =
                string.IsNullOrWhiteSpace(
                    data.LanguageCode)
                    ? ValidateLanguageCode(
                        _defaults.LanguageCode)
                    : ValidateLanguageCode(
                        data.LanguageCode);

            Changed?.Invoke();
        }

        public void SetMasterVolume(
            float value)
        {
            float normalizedValue =
                NormalizeVolume(value);

            if (ApproximatelyEqual(
                    MasterVolume,
                    normalizedValue))
            {
                return;
            }

            MasterVolume =
                normalizedValue;

            Changed?.Invoke();
        }

        public void SetMusicVolume(
            float value)
        {
            float normalizedValue =
                NormalizeVolume(value);

            if (ApproximatelyEqual(
                    MusicVolume,
                    normalizedValue))
            {
                return;
            }

            MusicVolume =
                normalizedValue;

            Changed?.Invoke();
        }

        public void SetSoundVolume(
            float value)
        {
            float normalizedValue =
                NormalizeVolume(value);

            if (ApproximatelyEqual(
                    SoundVolume,
                    normalizedValue))
            {
                return;
            }

            SoundVolume =
                normalizedValue;

            Changed?.Invoke();
        }

        public void SetVibrationEnabled(
            bool enabled)
        {
            if (VibrationEnabled == enabled)
            {
                return;
            }

            VibrationEnabled =
                enabled;

            Changed?.Invoke();
        }

        public void SetLanguageCode(
            string languageCode)
        {
            string validLanguageCode =
                ValidateLanguageCode(
                    languageCode);

            if (string.Equals(
                    LanguageCode,
                    validLanguageCode,
                    StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            LanguageCode =
                validLanguageCode;

            Changed?.Invoke();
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

                LanguageCode =
                    LanguageCode
            };
        }

        private static float NormalizeVolume(
            float value)
        {
            if (float.IsNaN(value) ||
                float.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    value,
                    "Volume must be a finite value.");
            }

            if (value < 0f)
            {
                return 0f;
            }

            if (value > 1f)
            {
                return 1f;
            }

            return value;
        }

        private static float NormalizeLoadedVolume(
            float value,
            float fallback)
        {
            return float.IsNaN(value) ||
                   float.IsInfinity(value)
                ? NormalizeVolume(fallback)
                : NormalizeVolume(value);
        }

        private static bool ApproximatelyEqual(
            float left,
            float right)
        {
            return Math.Abs(
                       left - right) <=
                   VolumeComparisonTolerance;
        }

        private static string ValidateLanguageCode(
            string languageCode)
        {
            if (string.IsNullOrWhiteSpace(
                    languageCode))
            {
                throw new ArgumentException(
                    "Language code cannot be empty.",
                    nameof(languageCode));
            }

            return languageCode.Trim();
        }
    }
}
