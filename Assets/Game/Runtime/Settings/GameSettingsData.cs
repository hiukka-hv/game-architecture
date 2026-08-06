using System;

namespace Game.Settings
{
    [Serializable]
    public sealed class GameSettingsData
    {
        public float MasterVolume;

        public float MusicVolume;

        public float SoundVolume;

        public bool VibrationEnabled;

        public string QualityPresetId;

        public string LanguageCode;
    }
}
