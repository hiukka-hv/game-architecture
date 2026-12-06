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

        [SerializeField]
        private MonoBehaviour pauseButton;

        [SerializeField]
        private MonoBehaviour timerText;

        [SerializeField]
        private MonoBehaviour objectiveText;

        [SerializeField]
        [Tooltip("The screen's controls and texts; hidden while a mode draws its own HUD.")]
        private GameObject hudRoot;

        private IActionButtonView _returnToMenuButton;
        private IActionButtonView _pauseButton;
        private IUiTextContent _timerText;
        private IUiTextContent _objectiveText;
        private bool _isListening;

        public event Action ReturnToMenuRequested;
        public event Action PauseRequested;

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
            ResolveReferences();
        }

        public void SetReturnToMenuBusy(bool isBusy)
        {
            ResolveButton().SetBusy(isBusy);
        }

        public void SetReturnToMenuInteractable(bool isInteractable)
        {
            ResolveButton().SetInteractable(isInteractable);
        }

        public void SetPauseBusy(bool isBusy)
        {
            ResolveReferences();
            _pauseButton.SetBusy(isBusy);
        }

        public void SetPauseInteractable(bool isInteractable)
        {
            ResolveReferences();
            _pauseButton.SetInteractable(isInteractable);
        }

        public void SetTimerText(string value)
        {
            ResolveReferences();
            _timerText.SetLiteralText(value);
        }

        public void SetHudVisible(bool isVisible)
        {
            if (hudRoot != null)
            {
                hudRoot.SetActive(isVisible);
            }
        }

        public void SetObjectiveText(string value)
        {
            ResolveReferences();
            _objectiveText.SetLiteralText(value);
        }

        private void OnEnable()
        {
            if (_isListening)
            {
                return;
            }

            ResolveButton().Clicked += OnReturnToMenuClicked;
            ResolveReferences();
            _pauseButton.Clicked += OnPauseClicked;
            _isListening = true;
        }

        private void OnDisable()
        {
            if (!_isListening || _returnToMenuButton == null)
            {
                return;
            }

            _returnToMenuButton.Clicked -= OnReturnToMenuClicked;
            _pauseButton.Clicked -= OnPauseClicked;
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

        private void ResolveReferences()
        {
            _ = ResolveButton();
            _pauseButton = Resolve<IActionButtonView>(
                pauseButton,
                nameof(pauseButton));
            _timerText = Resolve<IUiTextContent>(timerText, nameof(timerText));
            _objectiveText = Resolve<IUiTextContent>(
                objectiveText,
                nameof(objectiveText));
        }

        private T Resolve<T>(MonoBehaviour value, string fieldName)
            where T : class
        {
            if (value is T resolved)
            {
                return resolved;
            }

            throw new InvalidOperationException(
                $"Gameplay view '{name}' field '{fieldName}' must implement " +
                $"{typeof(T).Name}.");
        }

        private void OnReturnToMenuClicked()
        {
            ReturnToMenuRequested?.Invoke();
        }

        private void OnPauseClicked()
        {
            PauseRequested?.Invoke();
        }
    }
}
