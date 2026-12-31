using System;
using UnityEngine;
using UnityArchitect.Systems.Presentation;

namespace Game.Settings
{
    [DisallowMultipleComponent]
    public sealed class RestorePurchasesView : MonoBehaviour, IRestorePurchasesView
    {
        [Tooltip("The whole row, or the button itself; hidden on a store that needs no restore button.")]
        [SerializeField]
        private GameObject row;

        [SerializeField]
        private MonoBehaviour restoreButton;

        private IActionButtonView _restoreButton;
        private bool _isListening;

        public event Action RestoreRequested;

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
            _restoreButton.SetBusy(isBusy);
            _restoreButton.SetInteractable(!isBusy);
        }

        private void OnEnable()
        {
            if (_isListening)
            {
                return;
            }

            ResolveReferences();
            _restoreButton.Clicked += HandleClicked;
            _isListening = true;
        }

        private void OnDisable()
        {
            if (!_isListening)
            {
                return;
            }

            _restoreButton.Clicked -= HandleClicked;
            _isListening = false;
        }

        private void ResolveReferences()
        {
            if (row == null)
            {
                throw new InvalidOperationException($"Restore purchases view '{name}' has no row assigned.");
            }

            _restoreButton = restoreButton as IActionButtonView
                ?? throw new InvalidOperationException(
                    $"Restore purchases view '{name}' field 'restoreButton' must implement IActionButtonView.");
        }

        private void HandleClicked()
        {
            RestoreRequested?.Invoke();
        }
    }
}
