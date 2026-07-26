using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityArchitect.Platforms.Unity.MVP;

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
        private TextMeshProUGUI messageText;

        [SerializeField]
        private Image progressFill;

        [Header("Content")]
        [SerializeField]
        private string loadingMessage;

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

        public bool IsVisible =>
            gameObject.activeSelf &&
            canvasGroup.alpha > 0.001f;

        public void SetProgress(
            float progress,
            string message = null)
        {
            float normalized = Mathf.Clamp01(progress);
            string content = string.IsNullOrWhiteSpace(message)
                ? loadingMessage
                : message.Trim();

            messageText.text =
                $"{content}\n{Mathf.RoundToInt(normalized * 100f)}%";

            if (progressFill != null)
            {
                progressFill.fillAmount = normalized;

                RectTransform fillTransform =
                    progressFill.rectTransform;
                Vector2 maximumAnchor =
                    fillTransform.anchorMax;
                maximumAnchor.x = normalized;
                fillTransform.anchorMax = maximumAnchor;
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

            if (messageText == null)
            {
                throw new InvalidOperationException(
                    "Loading message text is not assigned.");
            }
        }

        private void ValidateConfiguration()
        {
            if (string.IsNullOrWhiteSpace(
                    loadingMessage))
            {
                throw new InvalidOperationException(
                    "Loading message is not configured.");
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
