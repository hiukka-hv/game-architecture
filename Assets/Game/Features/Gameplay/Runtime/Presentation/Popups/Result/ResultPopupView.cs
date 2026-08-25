using System;
using UnityEngine;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Presentation;

namespace Game.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class ResultPopupView : MonoBehaviour, IPresenterView
    {
        [SerializeField]
        private MonoBehaviour titleText;

        [SerializeField]
        private MonoBehaviour summaryText;

        [SerializeField]
        private MonoBehaviour returnToMenuButton;

        private IUiTextContent _titleText;
        private IUiTextContent _summaryText;
        private IActionButtonView _returnToMenuButton;
        private bool _isListening;

        public event Action ReturnToMenuRequested;

        public void ValidateConfiguration()
        {
            ResolveReferences();
        }

        public void SetTitleText(string value)
        {
            ResolveReferences();
            _titleText.SetLiteralText(value);
        }

        public void SetSummaryText(string value)
        {
            ResolveReferences();
            _summaryText.SetLiteralText(value);
        }

        public void SetReturnToMenuBusy(bool isBusy)
        {
            ResolveReferences();
            _returnToMenuButton.SetBusy(isBusy);
        }

        public void SetReturnToMenuInteractable(bool isInteractable)
        {
            ResolveReferences();
            _returnToMenuButton.SetInteractable(isInteractable);
        }

        private void OnEnable()
        {
            if (_isListening)
            {
                return;
            }

            ResolveReferences();
            _returnToMenuButton.Clicked += OnReturnToMenuClicked;
            _isListening = true;
        }

        private void OnDisable()
        {
            if (!_isListening)
            {
                return;
            }

            _returnToMenuButton.Clicked -= OnReturnToMenuClicked;
            _isListening = false;
        }

        private void ResolveReferences()
        {
            _titleText = Resolve<IUiTextContent>(titleText, nameof(titleText));
            _summaryText = Resolve<IUiTextContent>(
                summaryText,
                nameof(summaryText));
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
                $"Result popup '{name}' field '{fieldName}' must implement " +
                $"{typeof(T).Name}.");
        }

        private void OnReturnToMenuClicked() =>
            ReturnToMenuRequested?.Invoke();
    }
}
