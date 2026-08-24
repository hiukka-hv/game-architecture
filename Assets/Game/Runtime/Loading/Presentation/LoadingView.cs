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
    public sealed class LoadingView :
        MonoBehaviour,
        IView
    {
        [Header("References")]
        [SerializeField]
        private CanvasGroup canvasGroup;

        [SerializeField]
        private RectTransform indicatorTransform;

        [SerializeField]
        private Image indicatorImage;

        [SerializeField]
        private MonoBehaviour messageText;

        [SerializeField]
        private Image progressFill;

        [Header("Content")]
        [SerializeField]
        private string loadingMessageKey;

        [Header("Animation")]
        [Min(0f)]
        [SerializeField]
        private float showDuration;

        [Min(0f)]
        [SerializeField]
        private float hideDuration;

        [Min(0f)]
        [SerializeField]
        private float rotationSpeed;

        private CancellationTokenSource _rotationCancellation;
        private ILocalizedUiTextContent _messageText;
        private string _lastProgressMessage;
        private int _lastProgressPercentage = -1;
        private float _lastFillAmount = -1f;

        public bool IsVisible =>
            gameObject.activeSelf &&
            canvasGroup.alpha > 0.001f;

        public void SetProgress(
            float progress,
            string message = null)
        {
            float normalized = Mathf.Clamp01(progress);
            string content = string.IsNullOrWhiteSpace(message)
                ? loadingMessageKey
                : message;
            int percentage =
                Mathf.RoundToInt(normalized * 100f);

            if (_lastProgressPercentage != percentage ||
                !string.Equals(
                    _lastProgressMessage,
                    content,
                    StringComparison.Ordinal))
            {
                ResolveMessageText().SetLocalizationKey(content);
                ResolveMessageText().SetArguments(percentage);

                _lastProgressMessage = content;
                _lastProgressPercentage = percentage;
            }

            if (progressFill != null &&
                !Mathf.Approximately(
                    _lastFillAmount,
                    normalized))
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
            CancelRotation();

            gameObject.SetActive(true);

            canvasGroup.alpha = 1f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = true;

            StartRotation();
        }

        public void Hide()
        {
            CancelRotation();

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
                    CancelRotation();

                    gameObject.SetActive(true);

                    canvasGroup.interactable = false;
                    canvasGroup.blocksRaycasts = true;

                    StartRotation();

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

        private void StartRotation()
        {
            if (rotationSpeed <= 0f)
            {
                return;
            }

            _rotationCancellation =
                CancellationTokenSource.CreateLinkedTokenSource(
                    this.GetCancellationTokenOnDestroy());

            RotateIndicatorAsync(
                    _rotationCancellation.Token)
                .Forget();
        }

        private void RestoreVisibleState()
        {
            if (this == null)
            {
                return;
            }

            Show();
        }

        private async UniTaskVoid RotateIndicatorAsync(
            CancellationToken cancellationToken)
        {
            try
            {
                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    indicatorTransform.Rotate(
                        0f,
                        0f,
                        -rotationSpeed *
                        Time.unscaledDeltaTime);

                    await UniTask.Yield(
                        PlayerLoopTiming.Update,
                        cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
            }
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

                elapsed +=
                    Time.unscaledDeltaTime;

                float progress =
                    Mathf.Clamp01(
                        elapsed / duration);

                canvasGroup.alpha =
                    Mathf.Lerp(
                        from,
                        to,
                        SmoothStep(progress));

                await UniTask.Yield(
                    PlayerLoopTiming.Update,
                    cancellationToken);
            }

            canvasGroup.alpha = to;
        }

        private void CancelRotation()
        {
            if (_rotationCancellation == null)
            {
                return;
            }

            _rotationCancellation.Cancel();
            _rotationCancellation.Dispose();
            _rotationCancellation = null;
        }

        private void OnDestroy()
        {
            CancelRotation();
        }

        private void ValidateReferences()
        {
            if (canvasGroup == null)
            {
                throw new InvalidOperationException(
                    "Loading CanvasGroup is not assigned.");
            }

            if (indicatorTransform == null)
            {
                throw new InvalidOperationException(
                    "Loading indicator transform is not assigned.");
            }

            if (indicatorImage == null)
            {
                throw new InvalidOperationException(
                    "Loading indicator image is not assigned.");
            }

            ResolveMessageText();

            if (progressFill != null &&
                progressFill.type != Image.Type.Filled)
            {
                throw new InvalidOperationException(
                    "Loading progress image must use the Filled image type.");
            }
        }

        private void ValidateConfiguration()
        {
            if (string.IsNullOrWhiteSpace(
                    loadingMessageKey))
            {
                throw new InvalidOperationException(
                    "Loading message localization key is not configured.");
            }

            ValidateFiniteNonNegative(
                showDuration,
                nameof(showDuration));

            ValidateFiniteNonNegative(
                hideDuration,
                nameof(hideDuration));

            ValidateFiniteNonNegative(
                rotationSpeed,
                nameof(rotationSpeed));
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

        private static float SmoothStep(
            float value)
        {
            return value *
                   value *
                   (3f - 2f * value);
        }
    }
}
