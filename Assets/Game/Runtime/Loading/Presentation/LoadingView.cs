using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Presentation;

namespace Game.Loading
{
    [DisallowMultipleComponent]
    public abstract class LoadingView : MonoBehaviour, IView
    {
        [Header("References")]
        [SerializeField]
        private CanvasGroup canvasGroup;

        [SerializeField]
        private MonoBehaviour messageText;

        [SerializeField]
        private Image progressFill;

        [Header("Animation")]
        [Min(0f)]
        [SerializeField]
        private float showDuration;

        [Min(0f)]
        [SerializeField]
        private float hideDuration;

        private ILocalizedUiTextContent _messageText;
        private int _lastProgressPercentage = -1;
        private float _lastFillAmount = -1f;

        public bool IsVisible =>
            gameObject.activeSelf &&
            canvasGroup.alpha > 0.001f;

        public void SetProgress(
            float progress,
            string messageLocalizationKey = null)
        {
            float normalized = Mathf.Clamp01(progress);
            int percentage = Mathf.RoundToInt(normalized * 100f);
            ILocalizedUiTextContent localizedText = ResolveMessageText();

            if (!string.IsNullOrWhiteSpace(messageLocalizationKey) &&
                !string.Equals(
                    localizedText.LocalizationKey,
                    messageLocalizationKey,
                    StringComparison.Ordinal))
            {
                localizedText.SetLocalizationKey(messageLocalizationKey);
                _lastProgressPercentage = -1;
            }

            if (_lastProgressPercentage != percentage)
            {
                localizedText.SetArguments(percentage);
                _lastProgressPercentage = percentage;
            }

            if (!Mathf.Approximately(_lastFillAmount, normalized))
            {
                progressFill.fillAmount = normalized;
                _lastFillAmount = normalized;
            }
        }

        private void Awake()
        {
            ValidateReferences();
            ValidateConfiguration();

            SetProgress(0f);
            Hide();
        }

        public void Show()
        {
            gameObject.SetActive(true);

            canvasGroup.alpha = 1f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = true;

            OnShown();
        }

        public void Hide()
        {
            OnHidden();

            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            gameObject.SetActive(false);
        }

        public async UniTask ShowAsync(
            CancellationToken cancellationToken = default)
        {
            using (CancellationTokenSource operationSource =
                   CancellationTokenSource.CreateLinkedTokenSource(
                       cancellationToken,
                       this.GetCancellationTokenOnDestroy()))
            {
                try
                {
                    gameObject.SetActive(true);

                    canvasGroup.interactable = false;
                    canvasGroup.blocksRaycasts = true;

                    OnShown();

                    await FadeAsync(
                        canvasGroup.alpha,
                        1f,
                        showDuration,
                        operationSource.Token);
                }
                catch
                {
                    RestoreVisibleState();
                    throw;
                }
            }
        }

        public async UniTask HideAsync(
            CancellationToken cancellationToken = default)
        {
            using (CancellationTokenSource operationSource =
                   CancellationTokenSource.CreateLinkedTokenSource(
                       cancellationToken,
                       this.GetCancellationTokenOnDestroy()))
            {
                try
                {
                    await FadeAsync(
                        canvasGroup.alpha,
                        0f,
                        hideDuration,
                        operationSource.Token);

                    Hide();
                }
                catch
                {
                    RestoreVisibleState();
                    throw;
                }
            }
        }

        protected virtual void OnShown()
        {
        }

        protected virtual void OnHidden()
        {
        }

        private void RestoreVisibleState()
        {
            if (this == null)
            {
                return;
            }

            Show();
        }

        private async UniTask FadeAsync(
            float from,
            float to,
            float duration,
            CancellationToken cancellationToken)
        {
            if (duration <= 0f)
            {
                canvasGroup.alpha = to;
                return;
            }

            float elapsed = 0f;

            while (elapsed < duration)
            {
                cancellationToken.ThrowIfCancellationRequested();
                elapsed += Time.unscaledDeltaTime;

                float progress = Mathf.Clamp01(elapsed / duration);
                canvasGroup.alpha = Mathf.Lerp(
                    from,
                    to,
                    SmoothStep(progress));

                await UniTask.Yield(
                    PlayerLoopTiming.Update,
                    cancellationToken);
            }

            canvasGroup.alpha = to;
        }

        private void ValidateReferences()
        {
            if (canvasGroup == null)
            {
                throw new InvalidOperationException(
                    "Loading CanvasGroup is not assigned.");
            }

            ResolveMessageText();

            if (progressFill == null)
            {
                throw new InvalidOperationException(
                    "Loading progress image is not assigned.");
            }

            if (progressFill.type != Image.Type.Filled)
            {
                throw new InvalidOperationException(
                    "Loading progress image must use the Filled image type.");
            }
        }

        private void ValidateConfiguration()
        {
            ValidateFiniteNonNegative(showDuration, nameof(showDuration));
            ValidateFiniteNonNegative(hideDuration, nameof(hideDuration));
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
                    $"Loading view '{name}' messageText must implement " +
                    $"{nameof(ILocalizedUiTextContent)}.");
            }

            return _messageText;
        }

        private static void ValidateFiniteNonNegative(
            float value,
            string fieldName)
        {
            if (float.IsNaN(value) ||
                float.IsInfinity(value) ||
                value < 0f)
            {
                throw new InvalidOperationException(
                    $"Loading field '{fieldName}' must be a finite, non-negative value.");
            }
        }

        private static float SmoothStep(float value)
        {
            return value * value * (3f - 2f * value);
        }
    }
}
