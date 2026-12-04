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
        private MonoBehaviour rewardStatusText;

        [SerializeField]
        private MonoBehaviour rewardButton;

        [SerializeField]
        private MonoBehaviour returnToMenuButton;

        [Tooltip("Optional. Starts a new attempt of the same level after a loss; hidden when not assigned.")]
        [SerializeField]
        private MonoBehaviour retryButton;

        private IUiTextContent _titleText;
        private IUiTextContent _summaryText;
        private ILocalizedUiTextContent _rewardStatusText;
        private IActionButtonView _rewardButton;
        private IActionButtonView _returnToMenuButton;
        private IActionButtonView _retryButton;
        private bool _isListening;

        public event Action RewardRequested;
        public event Action ReturnToMenuRequested;
        public event Action RetryRequested;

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

        public void SetRewardStatus(
            string localizationKey,
            params object[] arguments)
        {
            ResolveReferences();
            _rewardStatusText.SetLocalizationKey(localizationKey);
            _rewardStatusText.SetArguments(arguments);
        }

        public void ClearRewardStatus()
        {
            ResolveReferences();
            _rewardStatusText.SetLiteralText(string.Empty);
        }

        public void SetRewardBusy(bool isBusy)
        {
            ResolveReferences();
            _rewardButton.SetBusy(isBusy);
        }

        public void SetRewardInteractable(bool isInteractable)
        {
            ResolveReferences();
            _rewardButton.SetInteractable(isInteractable);
        }

        public void SetRewardVisible(bool isVisible)
        {
            ResolveReferences();
            _rewardButton.SetVisible(isVisible);
            if (rewardStatusText.gameObject.activeSelf != isVisible)
            {
                rewardStatusText.gameObject.SetActive(isVisible);
            }
        }

        public void SetRetryVisible(bool isVisible)
        {
            ResolveReferences();
            _retryButton?.SetVisible(isVisible);
        }

        public void SetRetryInteractable(bool isInteractable)
        {
            ResolveReferences();
            _retryButton?.SetInteractable(isInteractable);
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
            _rewardButton.Clicked += OnRewardClicked;
            _returnToMenuButton.Clicked += OnReturnToMenuClicked;
            if (_retryButton != null)
            {
                _retryButton.Clicked += OnRetryClicked;
            }

            _isListening = true;
        }

        private void OnDisable()
        {
            if (!_isListening)
            {
                return;
            }

            _rewardButton.Clicked -= OnRewardClicked;
            _returnToMenuButton.Clicked -= OnReturnToMenuClicked;
            if (_retryButton != null)
            {
                _retryButton.Clicked -= OnRetryClicked;
            }

            _isListening = false;
        }

        private void ResolveReferences()
        {
            _titleText = Resolve<IUiTextContent>(titleText, nameof(titleText));
            _summaryText = Resolve<IUiTextContent>(
                summaryText,
                nameof(summaryText));
            _rewardStatusText = Resolve<ILocalizedUiTextContent>(
                rewardStatusText,
                nameof(rewardStatusText));
            _rewardButton = Resolve<IActionButtonView>(
                rewardButton,
                nameof(rewardButton));
            _returnToMenuButton = Resolve<IActionButtonView>(
                returnToMenuButton,
                nameof(returnToMenuButton));
            _retryButton = retryButton == null
                ? null
                : Resolve<IActionButtonView>(retryButton, nameof(retryButton));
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

        private void OnRetryClicked() =>
            RetryRequested?.Invoke();

        private void OnRewardClicked() =>
            RewardRequested?.Invoke();
    }
}
