using System;
using UnityEngine;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Presentation;

namespace Game.Persistent.Analytics.Consent
{
    [DisallowMultipleComponent]
    public sealed class AnalyticsConsentView :
        MonoBehaviour,
        IPresenterView
    {
        [SerializeField]
        private MonoBehaviour titleText;

        [SerializeField]
        private MonoBehaviour messageText;

        [SerializeField]
        private MonoBehaviour allowButton;

        [SerializeField]
        private MonoBehaviour allowButtonText;

        [SerializeField]
        private MonoBehaviour declineButton;

        [SerializeField]
        private MonoBehaviour declineButtonText;

        private ILocalizedUiTextContent _titleText;
        private ILocalizedUiTextContent _messageText;
        private IActionButtonView _allowButton;
        private ILocalizedUiTextContent _allowButtonText;
        private IActionButtonView _declineButton;
        private ILocalizedUiTextContent _declineButtonText;
        private bool _isListening;

        public event Action AllowRequested;
        public event Action DeclineRequested;

        public void ValidateConfiguration()
        {
            ResolveReferences();
        }

        public void Configure(AnalyticsConsentPresentationConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            config.Validate();
            ResolveReferences();
            _titleText.SetLocalizationKey(config.TitleKey);
            _messageText.SetLocalizationKey(config.MessageKey);
            _allowButtonText.SetLocalizationKey(config.AllowActionKey);
            _declineButtonText.SetLocalizationKey(config.DeclineActionKey);
        }

        public void SetState(bool isVisible, bool isSubmitting)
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
            _allowButton.SetBusy(isSubmitting);
            _allowButton.SetInteractable(!isSubmitting);
            _declineButton.SetInteractable(!isSubmitting);
        }

        private void OnEnable()
        {
            if (_isListening)
            {
                return;
            }

            ResolveReferences();
            _allowButton.Clicked += OnAllowClicked;
            _declineButton.Clicked += OnDeclineClicked;
            _isListening = true;
        }

        private void OnDisable()
        {
            if (!_isListening)
            {
                return;
            }

            _allowButton.Clicked -= OnAllowClicked;
            _declineButton.Clicked -= OnDeclineClicked;
            _isListening = false;
        }

        private void OnAllowClicked()
        {
            AllowRequested?.Invoke();
        }

        private void OnDeclineClicked()
        {
            DeclineRequested?.Invoke();
        }

        private void ResolveReferences()
        {
            _titleText = Resolve<ILocalizedUiTextContent>(
                titleText,
                nameof(titleText));
            _messageText = Resolve<ILocalizedUiTextContent>(
                messageText,
                nameof(messageText));
            _allowButton = Resolve<IActionButtonView>(
                allowButton,
                nameof(allowButton));
            _allowButtonText = Resolve<ILocalizedUiTextContent>(
                allowButtonText,
                nameof(allowButtonText));
            _declineButton = Resolve<IActionButtonView>(
                declineButton,
                nameof(declineButton));
            _declineButtonText = Resolve<ILocalizedUiTextContent>(
                declineButtonText,
                nameof(declineButtonText));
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
                $"Analytics consent '{fieldName}' must reference a " +
                $"component implementing '{typeof(TContract).FullName}'.");
        }
    }
}
