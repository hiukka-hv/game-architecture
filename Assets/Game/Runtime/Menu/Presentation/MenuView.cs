using System;
using UnityEngine;
using UnityArchitect.Systems.Presentation;

namespace Game.Menu
{
    [DisallowMultipleComponent]
    public sealed class MenuView : MonoBehaviour, IMenuView
    {
        [SerializeField]
        private MonoBehaviour settingsButton;

        private IActionButtonView _settingsButton;
        private bool _isListening;

        public event Action SettingsRequested;

        public void ValidateConfiguration()
        {
            _ = ResolveButton();
        }

        public void SetSettingsBusy(bool isBusy)
        {
            ResolveButton().SetBusy(isBusy);
        }

        public void SetSettingsInteractable(bool isInteractable)
        {
            ResolveButton().SetInteractable(isInteractable);
        }

        private void OnEnable()
        {
            if (_isListening)
            {
                return;
            }

            ResolveButton().Clicked += OnSettingsClicked;
            _isListening = true;
        }

        private void OnDisable()
        {
            if (!_isListening || _settingsButton == null)
            {
                return;
            }

            _settingsButton.Clicked -= OnSettingsClicked;
            _isListening = false;
        }

        private IActionButtonView ResolveButton()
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

        private void OnSettingsClicked()
        {
            SettingsRequested?.Invoke();
        }
    }
}
