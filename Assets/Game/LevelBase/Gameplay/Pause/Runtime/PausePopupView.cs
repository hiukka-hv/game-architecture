using System;
using UnityEngine;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Presentation;

namespace Game.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class PausePopupView : MonoBehaviour, IPresenterView
    {
        [SerializeField]
        private MonoBehaviour resumeButton;

        [SerializeField]
        private MonoBehaviour returnToMenuButton;

        private IActionButtonView _resumeButton;
        private IActionButtonView _returnToMenuButton;
        private bool _isListening;

        public event Action ResumeRequested;
        public event Action ReturnToMenuRequested;

        public void ValidateConfiguration()
        {
            ResolveReferences();
        }

        public void SetControlsInteractable(bool isInteractable)
        {
            ResolveReferences();
            _resumeButton.SetInteractable(isInteractable);
            _returnToMenuButton.SetInteractable(isInteractable);
        }

        public void SetResumeBusy(bool isBusy)
        {
            ResolveReferences();
            _resumeButton.SetBusy(isBusy);
        }

        public void SetReturnToMenuBusy(bool isBusy)
        {
            ResolveReferences();
            _returnToMenuButton.SetBusy(isBusy);
        }

        private void OnEnable()
        {
            if (_isListening)
            {
                return;
            }

            ResolveReferences();
            _resumeButton.Clicked += OnResumeClicked;
            _returnToMenuButton.Clicked += OnReturnToMenuClicked;
            _isListening = true;
        }

        private void OnDisable()
        {
            if (!_isListening)
            {
                return;
            }

            _resumeButton.Clicked -= OnResumeClicked;
            _returnToMenuButton.Clicked -= OnReturnToMenuClicked;
            _isListening = false;
        }

        private void ResolveReferences()
        {
            _resumeButton = Resolve<IActionButtonView>(
                resumeButton,
                nameof(resumeButton));
            _returnToMenuButton = Resolve<IActionButtonView>(
                returnToMenuButton,
                nameof(returnToMenuButton));
        }

        private T Resolve<T>(MonoBehaviour value, string fieldName)
            where T : class
        {
            if (value is T resolved)
            {
                return resolved;
            }

            throw new InvalidOperationException(
                $"Pause popup '{name}' field '{fieldName}' must implement " +
                $"{typeof(T).Name}.");
        }

        private void OnResumeClicked() => ResumeRequested?.Invoke();

        private void OnReturnToMenuClicked() =>
            ReturnToMenuRequested?.Invoke();
    }
}
