using System;
using UnityEngine;
using UnityArchitect.Systems.Presentation;

namespace Game.Menu
{
    [DisallowMultipleComponent]
    public sealed class MenuView : MonoBehaviour, IMenuView
    {
        [SerializeField]
        private MonoBehaviour startButton;

        [SerializeField]
        private MonoBehaviour settingsButton;

        private IActionButtonView _startButton;
        private IActionButtonView _settingsButton;
        private bool _isListening;

        public event Action StartRequested;

        public event Action SettingsRequested;

        public void ValidateConfiguration()
        {
            _ = ResolveStartButton();
            _ = ResolveSettingsButton();
        }

        public void SetStartBusy(bool isBusy)
        {
            ResolveStartButton().SetBusy(isBusy);
        }

        public void SetStartInteractable(bool isInteractable)
        {
            ResolveStartButton().SetInteractable(isInteractable);
        }

        public void SetSettingsBusy(bool isBusy)
        {
            ResolveSettingsButton().SetBusy(isBusy);
        }

        public void SetSettingsInteractable(bool isInteractable)
        {
            ResolveSettingsButton().SetInteractable(isInteractable);
        }

        private void OnEnable()
        {
            if (_isListening)
            {
                return;
            }

            ResolveStartButton().Clicked += OnStartClicked;
            ResolveSettingsButton().Clicked += OnSettingsClicked;
            _isListening = true;
        }

        private void OnDisable()
        {
            if (!_isListening)
            {
                return;
            }

            if (_startButton != null)
            {
                _startButton.Clicked -= OnStartClicked;
            }

            if (_settingsButton != null)
            {
                _settingsButton.Clicked -= OnSettingsClicked;
            }

            _isListening = false;
        }

        private IActionButtonView ResolveStartButton()
        {
            if (_startButton != null)
            {
                return _startButton;
            }

            _startButton = startButton as IActionButtonView;
            if (_startButton == null)
            {
                throw new InvalidOperationException(
                    $"Menu view '{name}' Start button must implement " +
                    $"{nameof(IActionButtonView)}.");
            }

            return _startButton;
        }

        private IActionButtonView ResolveSettingsButton()
        {
            if (_settingsButton != null)
            {
                return _settingsButton;
            }

            _settingsButton = settingsButton as IActionButtonView;
            if (_settingsButton == null)
            {
                throw new InvalidOperationException(
                    $"Menu view '{name}' Settings button must implement " +
                    $"{nameof(IActionButtonView)}.");
            }

            return _settingsButton;
        }

        private void OnStartClicked()
        {
            StartRequested?.Invoke();
        }

        private void OnSettingsClicked()
        {
            SettingsRequested?.Invoke();
        }
    }
}
