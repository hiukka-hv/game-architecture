using System;

namespace Game.Settings
{
    [Flags]
    public enum GameSettingsChange
    {
        None = 0,
        MasterVolume = 1 << 0,
        MusicVolume = 1 << 1,
        SoundVolume = 1 << 2,
        Vibration = 1 << 3,
        Language = 1 << 4,
        Quality = 1 << 5,
        Audio = MasterVolume | MusicVolume | SoundVolume,
        All = Audio | Vibration | Language | Quality
    }
}
