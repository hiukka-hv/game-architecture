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

        [SerializeField]
        private MonoBehaviour retryButton;

        private IActionButtonView _resumeButton;
        private IActionButtonView _returnToMenuButton;
        private IActionButtonView _retryButton;
        private bool _isListening;

        public event Action ResumeRequested;
        public event Action ReturnToMenuRequested;
        public event Action RetryRequested;

        public void ValidateConfiguration()
        {
            ResolveReferences();
        }

        public void SetControlsInteractable(bool isInteractable)
        {
            ResolveReferences();
            _resumeButton.SetInteractable(isInteractable);
            _returnToMenuButton.SetInteractable(isInteractable);
            _retryButton.SetInteractable(isInteractable);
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

        public void SetRetryBusy(bool isBusy)
        {
            ResolveReferences();
            _retryButton.SetBusy(isBusy);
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
            _retryButton.Clicked += OnRetryClicked;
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
            _retryButton.Clicked -= OnRetryClicked;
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
            _retryButton = Resolve<IActionButtonView>(
                retryButton,
                nameof(retryButton));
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

        private void OnRetryClicked() => RetryRequested?.Invoke();
    }
}
