using System;
using UnityEngine;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Presentation;

namespace Game.Persistent.ApplicationUi.Connectivity
{
    [DisallowMultipleComponent]
    public sealed class ConnectivityRequirementView :
        MonoBehaviour,
        IPresenterView
    {
        [SerializeField]
        private MonoBehaviour titleText;

        [SerializeField]
        private MonoBehaviour messageText;

        [SerializeField]
        private MonoBehaviour retryButton;

        [SerializeField]
        private MonoBehaviour retryButtonText;

        private ILocalizedUiTextContent _titleText;
        private ILocalizedUiTextContent _messageText;
        private IActionButtonView _retryButton;
        private ILocalizedUiTextContent _retryButtonText;
        private bool _isListening;

        public event Action RetryRequested;

        public void ValidateConfiguration()
        {
            ResolveReferences();
        }

        public void Configure(
            string titleLocalizationKey,
            string messageLocalizationKey,
            string retryLocalizationKey)
        {
            ResolveReferences();
            _titleText.SetLocalizationKey(titleLocalizationKey);
            _messageText.SetLocalizationKey(messageLocalizationKey);
            _retryButtonText.SetLocalizationKey(retryLocalizationKey);
        }

        public void SetState(bool isVisible, bool isChecking)
        {
            if (gameObject.activeSelf != isVisible)
            {
                gameObject.SetActive(isVisible);
            }

            if (!isVisible)
            {
                return;
            }

            ResolveReferences();
            _retryButton.SetBusy(isChecking);
            _retryButton.SetInteractable(!isChecking);
        }

        private void OnEnable()
        {
            if (_isListening)
            {
                return;
            }

            ResolveReferences();
            _retryButton.Clicked += OnRetryClicked;
            _isListening = true;
        }

        private void OnDisable()
        {
            if (!_isListening)
            {
                return;
            }

            _retryButton.Clicked -= OnRetryClicked;
            _isListening = false;
        }

        private void OnRetryClicked()
        {
            RetryRequested?.Invoke();
        }

        private void ResolveReferences()
        {
            _titleText = Resolve<ILocalizedUiTextContent>(
                titleText,
                nameof(titleText));
            _messageText = Resolve<ILocalizedUiTextContent>(
                messageText,
                nameof(messageText));
            _retryButton = Resolve<IActionButtonView>(
                retryButton,
                nameof(retryButton));
            _retryButtonText = Resolve<ILocalizedUiTextContent>(
                retryButtonText,
                nameof(retryButtonText));
        }

        private static TContract Resolve<TContract>(
            MonoBehaviour behaviour,
            string fieldName)
            where TContract : class
        {
            if (behaviour is TContract contract)
            {
                return contract;
            }

            throw new InvalidOperationException(
                $"Connectivity requirement '{fieldName}' must reference a " +
                $"component implementing '{typeof(TContract).FullName}'.");
        }
    }
}
