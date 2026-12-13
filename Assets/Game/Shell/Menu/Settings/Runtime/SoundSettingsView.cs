using System;
using UnityEngine;
using UnityArchitect.Systems.Presentation;

namespace Game.Settings
{
    [DisallowMultipleComponent]
    public sealed class SoundSettingsView : MonoBehaviour, ISoundSettingsView
    {
        [SerializeField]
        private MonoBehaviour musicToggle;

        [SerializeField]
        private MonoBehaviour soundToggle;

        [SerializeField]
        private MonoBehaviour vibrationToggle;

        private IToggleView _musicToggle;
        private IToggleView _soundToggle;
        private IToggleView _vibrationToggle;
        private bool _isListening;

        public event Action<bool> MusicChanged;

        public event Action<bool> SoundChanged;

        public event Action<bool> VibrationChanged;

        public void ValidateConfiguration()
        {
            ResolveReferences();
        }

        public void SetMusic(bool isOn)
        {
            ResolveReferences();
            _musicToggle.SetIsOn(isOn);
        }

        public void SetSound(bool isOn)
        {
            ResolveReferences();
            _soundToggle.SetIsOn(isOn);
        }

        public void SetVibration(bool isOn)
        {
            ResolveReferences();
            _vibrationToggle.SetIsOn(isOn);
        }

        private void OnEnable()
        {
            if (_isListening)
            {
                return;
            }

            ResolveReferences();
            _musicToggle.ValueChanged += HandleMusicChanged;
            _soundToggle.ValueChanged += HandleSoundChanged;
            _vibrationToggle.ValueChanged += HandleVibrationChanged;
            _isListening = true;
        }

        private void OnDisable()
        {
            if (!_isListening)
            {
                return;
            }

            _musicToggle.ValueChanged -= HandleMusicChanged;
            _soundToggle.ValueChanged -= HandleSoundChanged;
            _vibrationToggle.ValueChanged -= HandleVibrationChanged;
            _isListening = false;
        }

        private void ResolveReferences()
        {
            _musicToggle = Resolve(musicToggle, nameof(musicToggle));
            _soundToggle = Resolve(soundToggle, nameof(soundToggle));
            _vibrationToggle = Resolve(vibrationToggle, nameof(vibrationToggle));
        }

        private IToggleView Resolve(MonoBehaviour value, string fieldName)
        {
            if (value is IToggleView resolved)
            {
                return resolved;
            }

            throw new InvalidOperationException(
                $"Sound settings view '{name}' field '{fieldName}' must implement {nameof(IToggleView)}.");
        }

        private void HandleMusicChanged(bool isOn) => MusicChanged?.Invoke(isOn);

        private void HandleSoundChanged(bool isOn) => SoundChanged?.Invoke(isOn);

        private void HandleVibrationChanged(bool isOn) => VibrationChanged?.Invoke(isOn);
    }
}
