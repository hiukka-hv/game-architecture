using System;
using UnityEngine;
using UnityArchitect.Systems.Presentation;

namespace Game.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class GameplayView : MonoBehaviour, IGameplayView
    {
        [SerializeField]
        private RectTransform contentRoot;

        [SerializeField]
        private MonoBehaviour returnToMenuButton;

        private IActionButtonView _returnToMenuButton;
        private bool _isListening;

        public event Action ReturnToMenuRequested;

        public Transform ContentRoot
        {
            get
            {
                if (contentRoot == null)
                {
                    throw new InvalidOperationException(
                        $"Gameplay view '{name}' content root is not assigned.");
                }

                return contentRoot;
            }
        }

        public void ValidateConfiguration()
        {
            _ = ContentRoot;
            _ = ResolveButton();
        }

        public void SetReturnToMenuBusy(bool isBusy)
        {
            ResolveButton().SetBusy(isBusy);
        }

        public void SetReturnToMenuInteractable(bool isInteractable)
        {
            ResolveButton().SetInteractable(isInteractable);
        }

        private void OnEnable()
        {
            if (_isListening)
            {
                return;
            }

            ResolveButton().Clicked += OnReturnToMenuClicked;
            _isListening = true;
        }

        private void OnDisable()
        {
            if (!_isListening || _returnToMenuButton == null)
            {
                return;
            }

            _returnToMenuButton.Clicked -= OnReturnToMenuClicked;
            _isListening = false;
        }

        private IActionButtonView ResolveButton()
        {
            if (_returnToMenuButton != null)
            {
                return _returnToMenuButton;
            }

            _returnToMenuButton =
                returnToMenuButton as IActionButtonView;

            if (_returnToMenuButton == null)
            {
                throw new InvalidOperationException(
                    $"Gameplay view '{name}' Return button must implement " +
                    $"{nameof(IActionButtonView)}.");
            }

            return _returnToMenuButton;
        }

        private void OnReturnToMenuClicked()
        {
            ReturnToMenuRequested?.Invoke();
        }
    }
}
