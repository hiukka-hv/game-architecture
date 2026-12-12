using System;
using UnityEngine;
using UnityEngine.Serialization;
using UnityArchitect.Systems.Presentation;

namespace Game.Settings
{
    [DisallowMultipleComponent]
    public sealed class SettingsView : MonoBehaviour, ISettingsView
    {
        [Header("Values")]
        [SerializeField]
        private MonoBehaviour masterVolumeSlider;

        [SerializeField]
        private MonoBehaviour musicVolumeSlider;

        [SerializeField]
        private MonoBehaviour soundVolumeSlider;

        [SerializeField]
        private MonoBehaviour vibrationToggle;

        [SerializeField]
        [FormerlySerializedAs("languageButton")]
        [FormerlySerializedAs("languageValueButton")]
        private MonoBehaviour languageSelector;

        [SerializeField]
        [FormerlySerializedAs("qualityButton")]
        private MonoBehaviour qualityValueButton;

        [Header("Actions")]
        [SerializeField]
        private MonoBehaviour resetButton;

        [SerializeField]
        private MonoBehaviour saveButton;

        [SerializeField]
        private MonoBehaviour closeButton;

        [SerializeField]
        [FormerlySerializedAs("persistenceStatus")]
        private MonoBehaviour saveStatusText;

        private ISliderView _masterVolumeSlider;
        private ISliderView _musicVolumeSlider;
        private ISliderView _soundVolumeSlider;
        private IToggleView _vibrationToggle;
        private IOptionSelectorView _languageSelector;
        private IActionButtonView _qualityButton;
        private IActionButtonView _resetButton;
        private IActionButtonView _saveButton;
        private IActionButtonView _closeButton;
        private IUiTextContent _persistenceStatus;
        private bool _isListening;

        public event Action<float> MasterVolumeChanged;
        public event Action<float> MusicVolumeChanged;
        public event Action<float> SoundVolumeChanged;
        public event Action<bool> VibrationChanged;
        public event Action<int> LanguageSelected;
        public event Action NextQualityRequested;
        public event Action ResetRequested;
        public event Action SaveRequested;
        public event Action CloseRequested;

        public void ValidateConfiguration()
        {
            ResolveReferences();
        }

        public void SetMasterVolume(float value)
        {
            ResolveReferences();
            _masterVolumeSlider.SetValue(value);
        }

        public void SetMusicVolume(float value)
        {
            ResolveReferences();
            _musicVolumeSlider.SetValue(value);
        }

        public void SetSoundVolume(float value)
        {
            ResolveReferences();
            _soundVolumeSlider.SetValue(value);
        }

        public void SetVibration(bool isEnabled)
        {
            ResolveReferences();
            _vibrationToggle.SetIsOn(isEnabled);
        }

        public void SetLanguageOptions(
            System.Collections.Generic.IReadOnlyList<string> options)
        {
            ResolveReferences();
            _languageSelector.SetOptions(options);
        }

        public void SetLanguageIndex(int index)
        {
            ResolveReferences();
            _languageSelector.SetSelectedIndex(index);
        }

        public void SetQualityValue(string value)
        {
            ResolveReferences();
            _qualityButton.SetLabel(value);
        }

        public void SetSaveStatus(string value)
        {
            ResolveReferences();
            _persistenceStatus.SetLiteralText(value);
        }

        public void SetControlsInteractable(bool isInteractable)
        {
            ResolveReferences();
            _masterVolumeSlider.SetInteractable(isInteractable);
            _musicVolumeSlider.SetInteractable(isInteractable);
            _soundVolumeSlider.SetInteractable(isInteractable);
            _vibrationToggle.SetInteractable(isInteractable);
            _languageSelector.SetInteractable(isInteractable);
            _qualityButton.SetInteractable(isInteractable);
            _resetButton.SetInteractable(isInteractable);
            _saveButton.SetInteractable(isInteractable);
            _closeButton.SetInteractable(isInteractable);
        }

        public void SetSaveBusy(bool isBusy)
        {
            ResolveReferences();
            _saveButton.SetBusy(isBusy);
        }

        public void SetCloseBusy(bool isBusy)
        {
            ResolveReferences();
            _closeButton.SetBusy(isBusy);
        }

        private void OnEnable()
        {
            if (_isListening)
            {
                return;
            }

            ResolveReferences();
            _masterVolumeSlider.ValueChanged += OnMasterVolumeChanged;
            _musicVolumeSlider.ValueChanged += OnMusicVolumeChanged;
            _soundVolumeSlider.ValueChanged += OnSoundVolumeChanged;
            _vibrationToggle.ValueChanged += OnVibrationChanged;
            _languageSelector.SelectedIndexChanged += OnLanguageSelected;
            _qualityButton.Clicked += OnNextQualityRequested;
            _resetButton.Clicked += OnResetRequested;
            _saveButton.Clicked += OnSaveRequested;
            _closeButton.Clicked += OnCloseRequested;
            _isListening = true;
        }

        private void OnDisable()
        {
            if (!_isListening)
            {
                return;
            }

            _masterVolumeSlider.ValueChanged -= OnMasterVolumeChanged;
            _musicVolumeSlider.ValueChanged -= OnMusicVolumeChanged;
            _soundVolumeSlider.ValueChanged -= OnSoundVolumeChanged;
            _vibrationToggle.ValueChanged -= OnVibrationChanged;
            _languageSelector.SelectedIndexChanged -= OnLanguageSelected;
            _qualityButton.Clicked -= OnNextQualityRequested;
            _resetButton.Clicked -= OnResetRequested;
            _saveButton.Clicked -= OnSaveRequested;
            _closeButton.Clicked -= OnCloseRequested;
            _isListening = false;
        }

        private void ResolveReferences()
        {
            _masterVolumeSlider = Resolve<ISliderView>(
                masterVolumeSlider,
                nameof(masterVolumeSlider));
            _musicVolumeSlider = Resolve<ISliderView>(
                musicVolumeSlider,
                nameof(musicVolumeSlider));
            _soundVolumeSlider = Resolve<ISliderView>(
                soundVolumeSlider,
                nameof(soundVolumeSlider));
            _vibrationToggle = Resolve<IToggleView>(
                vibrationToggle,
                nameof(vibrationToggle));
            _languageSelector = Resolve<IOptionSelectorView>(
                languageSelector,
                nameof(languageSelector));
            _qualityButton = Resolve<IActionButtonView>(
                qualityValueButton,
                nameof(qualityValueButton));
            _resetButton = Resolve<IActionButtonView>(
                resetButton,
                nameof(resetButton));
            _saveButton = Resolve<IActionButtonView>(
                saveButton,
                nameof(saveButton));
            _closeButton = Resolve<IActionButtonView>(
                closeButton,
                nameof(closeButton));
            _persistenceStatus = Resolve<IUiTextContent>(
                saveStatusText,
                nameof(saveStatusText));
        }

        private T Resolve<T>(MonoBehaviour value, string fieldName)
            where T : class
        {
            if (value is T resolved)
            {
                return resolved;
            }

            throw new InvalidOperationException(
                $"Settings view '{name}' field '{fieldName}' must implement " +
                $"{typeof(T).Name}.");
        }

        private void OnMasterVolumeChanged(float value) =>
            MasterVolumeChanged?.Invoke(value);

        private void OnMusicVolumeChanged(float value) =>
            MusicVolumeChanged?.Invoke(value);

        private void OnSoundVolumeChanged(float value) =>
            SoundVolumeChanged?.Invoke(value);

        private void OnVibrationChanged(bool value) =>
            VibrationChanged?.Invoke(value);

        private void OnLanguageSelected(int index) =>
            LanguageSelected?.Invoke(index);

        private void OnNextQualityRequested() =>
            NextQualityRequested?.Invoke();

        private void OnResetRequested() => ResetRequested?.Invoke();

        private void OnSaveRequested() => SaveRequested?.Invoke();

        private void OnCloseRequested() => CloseRequested?.Invoke();
    }
}
