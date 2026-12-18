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
        private const float MaxFadeStep = 1f / 30f;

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

        public bool IsVisible => gameObject.activeSelf && canvasGroup != null && canvasGroup.alpha > 0.001f;

        public void SetProgress(float progress, string messageLocalizationKey = null)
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
            ApplyHiddenState();
        }

        private void ApplyHiddenState()
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            gameObject.SetActive(false);
        }

        public UniTask ShowAsync(CancellationToken cancellationToken = default) => ShowAsync(cancellationToken, CancellationToken.None);
        public UniTask HideAsync(CancellationToken cancellationToken = default) => HideAsync(cancellationToken, CancellationToken.None);

        internal UniTask ShowAsync(CancellationToken cancellationToken, CancellationToken lifetimeToken) =>
            AnimateAsync(true, cancellationToken, lifetimeToken);

        internal UniTask HideAsync(CancellationToken cancellationToken, CancellationToken lifetimeToken) =>
            AnimateAsync(false, cancellationToken, lifetimeToken);

        private async UniTask AnimateAsync(bool show, CancellationToken cancellationToken, CancellationToken lifetimeToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            lifetimeToken.ThrowIfCancellationRequested();
            CancellationToken destroyToken = this.GetCancellationTokenOnDestroy();
            using (CancellationTokenSource source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, lifetimeToken, destroyToken))
            {
                CancellationToken token = source.Token;
                token.ThrowIfCancellationRequested();
                float duration = show ? showDuration : hideDuration;
                ValidateFiniteNonNegative(duration, show ? nameof(showDuration) : nameof(hideDuration));
                try
                {
                    if (show)
                    {
                        gameObject.SetActive(true);
                        token.ThrowIfCancellationRequested();
                        canvasGroup.interactable = false;
                        canvasGroup.blocksRaycasts = true;
                        OnShown();
                        token.ThrowIfCancellationRequested();
                    }

                    await FadeAsync(canvasGroup.alpha, show ? 1f : 0f, duration, token);
                    token.ThrowIfCancellationRequested();

                    if (!show)
                    {
                        OnHidden();
                        token.ThrowIfCancellationRequested();
                        ApplyHiddenState();
                    }
                }
                catch
                {
                    RestoreVisibleState(destroyToken, lifetimeToken);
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

        private void RestoreVisibleState(CancellationToken destroyToken, CancellationToken lifetimeToken)
        {
            if (this == null || destroyToken.IsCancellationRequested || lifetimeToken.IsCancellationRequested)
            {
                return;
            }

            try
            {
                gameObject.SetActive(true);
                if (this == null || destroyToken.IsCancellationRequested || lifetimeToken.IsCancellationRequested)
                {
                    return;
                }

                canvasGroup.alpha = 1f;
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = true;
                OnShown();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private async UniTask FadeAsync(float from, float to, float duration, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (duration <= 0f)
            {
                canvasGroup.alpha = to;
                return;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                cancellationToken.ThrowIfCancellationRequested();
                // A long frame (a scene activating) would otherwise finish the fade in one step.
                elapsed += Mathf.Min(Time.unscaledDeltaTime, MaxFadeStep);

                float progress = Mathf.Clamp01(elapsed / duration);
                canvasGroup.alpha = Mathf.Lerp(from, to, SmoothStep(progress));

                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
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

        private static void ValidateFiniteNonNegative(float value, string fieldName)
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
