using System;
using UnityEngine;
using UnityArchitect.Systems.Presentation;

namespace Game.Settings
{
    /// <summary>The Settings row that reopens the advertising consent form.</summary>
    [DisallowMultipleComponent]
    public sealed class PrivacySettingsView : MonoBehaviour, IPrivacySettingsView
    {
        [Tooltip("The whole row; hidden when the player's region needs no privacy options.")]
        [SerializeField]
        private GameObject row;

        [SerializeField]
        private MonoBehaviour manageButton;

        private IActionButtonView _manageButton;
        private bool _isListening;

        public event Action ManageRequested;

        public void ValidateConfiguration()
        {
            ResolveReferences();
        }

        public void SetVisible(bool isVisible)
        {
            ResolveReferences();
            row.SetActive(isVisible);
        }

        public void SetBusy(bool isBusy)
        {
            ResolveReferences();
            _manageButton.SetBusy(isBusy);
            _manageButton.SetInteractable(!isBusy);
        }

        private void OnEnable()
        {
            if (_isListening)
            {
                return;
            }

            ResolveReferences();
            _manageButton.Clicked += HandleClicked;
            _isListening = true;
        }

        private void OnDisable()
        {
            if (!_isListening)
            {
                return;
            }

            _manageButton.Clicked -= HandleClicked;
            _isListening = false;
        }

        private void ResolveReferences()
        {
            if (row == null)
            {
                throw new InvalidOperationException($"Privacy settings view '{name}' has no row assigned.");
            }

            _manageButton = manageButton as IActionButtonView
                ?? throw new InvalidOperationException(
                    $"Privacy settings view '{name}' field 'manageButton' must implement IActionButtonView.");
        }

        private void HandleClicked()
        {
            ManageRequested?.Invoke();
        }
    }
}
