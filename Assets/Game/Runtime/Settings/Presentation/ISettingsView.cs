using System;
using System.Collections.Generic;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Settings
{
    public interface ISettingsView : IPresenterView
    {
        event Action<float> MasterVolumeChanged;
        event Action<float> MusicVolumeChanged;
        event Action<float> SoundVolumeChanged;
        event Action<bool> VibrationChanged;
        event Action<int> LanguageSelected;
        event Action NextQualityRequested;
        event Action ResetRequested;
        event Action SaveRequested;
        event Action CloseRequested;

        void SetMasterVolume(float value);

        void SetMusicVolume(float value);

        void SetSoundVolume(float value);

        void SetVibration(bool isEnabled);

        void SetLanguageOptions(IReadOnlyList<string> options);

        void SetLanguageIndex(int index);

        void SetQualityValue(string value);

        void SetSaveStatus(string value);

        void SetControlsInteractable(bool isInteractable);

        void SetSaveBusy(bool isBusy);

        void SetCloseBusy(bool isBusy);
    }
}
