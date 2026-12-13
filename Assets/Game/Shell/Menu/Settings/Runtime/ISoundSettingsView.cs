using System;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Settings
{
    /// <summary>On/off switches for music, sound and vibration, for popups that show no volume sliders.</summary>
    public interface ISoundSettingsView : IPresenterView
    {
        event Action<bool> MusicChanged;

        event Action<bool> SoundChanged;

        event Action<bool> VibrationChanged;

        void SetMusic(bool isOn);

        void SetSound(bool isOn);

        void SetVibration(bool isOn);
    }
}
