using System;
using UnityEngine;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Presentation;

namespace Game.Persistent.ApplicationUi.InAppNotifications
{
    [DisallowMultipleComponent]
    public sealed class InAppNotificationView : MonoBehaviour, IView
    {
        [SerializeField]
        private CanvasGroup canvasGroup;

        [SerializeField]
        private InAppNotificationMotion motion;

        [SerializeField]
        private MonoBehaviour messageText;

        [Header("Authored Severity States")]
        [SerializeField]
        private GameObject infoState;

        [SerializeField]
        private GameObject successState;

        [SerializeField]
        private GameObject warningState;

        [SerializeField]
        private GameObject errorState;

        private ILocalizedUiTextContent _messageText;

        public bool IsVisible =>
            gameObject.activeSelf && canvasGroup.alpha > 0.001f;

        public void Show(InAppNotificationRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            ILocalizedUiTextContent localizedText = ResolveMessageText();
            localizedText.SetLocalizationKey(request.LocalizationKey);
            localizedText.SetArguments(request.CopyArguments());

            SetSeverity(request.Severity);
            Show();
        }

        public void Show()
        {
            gameObject.SetActive(true);
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
            motion.ShowImmediate();
        }

        public void Hide()
        {
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
            motion.ResetForPool();
            gameObject.SetActive(false);
        }

        public void ValidateConfiguration()
        {
            if (canvasGroup == null)
            {
                throw new InvalidOperationException(
                    $"Notification view '{name}' CanvasGroup is not assigned.");
            }

            if (motion == null)
            {
                throw new InvalidOperationException(
                    $"Notification view '{name}' motion is not assigned.");
            }

            motion.ValidateConfiguration();

            ResolveMessageText();

            if (infoState == null ||
                successState == null ||
                warningState == null ||
                errorState == null)
            {
                throw new InvalidOperationException(
                    $"Notification view '{name}' requires all four authored " +
                    "severity state objects.");
            }
        }

        private void Awake()
        {
            ValidateConfiguration();
            motion.ResetForPool();
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        internal void Prepare(InAppNotificationRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            gameObject.SetActive(true);
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
            ILocalizedUiTextContent localizedText = ResolveMessageText();
            localizedText.SetLocalizationKey(request.LocalizationKey);
            localizedText.SetArguments(request.CopyArguments());
            SetSeverity(request.Severity);
        }

        internal void PlayEnter() => motion.PlayEnter();

        internal void PlayExit(Action completed) =>
            motion.PlayExit(completed);

        internal void CaptureLayoutPosition() =>
            motion.CaptureLayoutPosition();

        internal void PlayReflow() => motion.PlayReflow();

        internal void ResetForPool()
        {
            motion.ResetForPool();
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
            gameObject.SetActive(false);
        }

        private ILocalizedUiTextContent ResolveMessageText()
        {
            if (_messageText != null)
            {
                return _messageText;
            }

            _messageText = messageText as ILocalizedUiTextContent;
            if (_messageText == null)
            {
                throw new InvalidOperationException(
                    $"Notification view '{name}' messageText must implement " +
                    $"{nameof(ILocalizedUiTextContent)}.");
            }

            return _messageText;
        }

        private void SetSeverity(InAppNotificationSeverity severity)
        {
            infoState.SetActive(severity == InAppNotificationSeverity.Info);
            successState.SetActive(severity == InAppNotificationSeverity.Success);
            warningState.SetActive(severity == InAppNotificationSeverity.Warning);
            errorState.SetActive(severity == InAppNotificationSeverity.Error);
        }
    }
}
