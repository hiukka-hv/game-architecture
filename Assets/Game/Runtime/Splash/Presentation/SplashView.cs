using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Splash
{
    [DisallowMultipleComponent]
    public sealed class SplashView : MonoBehaviour, IView
    {
        [Header("References")]
        [SerializeField]
        private CanvasGroup canvasGroup;

        [SerializeField]
        private Image iconImage;

        [SerializeField]
        private TextMeshProUGUI nameText;

        [SerializeField]
        private RectTransform iconTransform;

        [SerializeField]
        private RectTransform nameTransform;

        [Header("Enter Animation")]
        [Min(0f)]
        [SerializeField]
        private float backgroundEnterDuration;

        [Min(0f)]
        [SerializeField]
        private float iconEnterDuration;

        [Min(0f)]
        [SerializeField]
        private float nameEnterDuration;

        [Min(0f)]
        [SerializeField]
        private float iconEnterDelay;

        [Min(0f)]
        [SerializeField]
        private float nameEnterDelay;

        [Min(0f)]
        [SerializeField]
        private float iconStartScale;

        [Min(0f)]
        [SerializeField]
        private float nameStartScale;

        [Header("Exit Animation")]
        [Min(0f)]
        [SerializeField]
        private float backgroundExitDuration;

        [Min(0f)]
        [SerializeField]
        private float iconExitDuration;

        [Min(0f)]
        [SerializeField]
        private float nameExitDuration;

        [Min(0f)]
        [SerializeField]
        private float iconExitDelay;

        [Min(0f)]
        [SerializeField]
        private float nameExitDelay;

        [Min(0f)]
        [SerializeField]
        private float iconExitScale;

        [Min(0f)]
        [SerializeField]
        private float nameExitScale;

        private Sprite _applicationIconSprite;
        private float _titleFontSizeMax;

        public bool IsVisible =>
            gameObject.activeSelf &&
            canvasGroup != null &&
            canvasGroup.alpha > 0.001f;

        private void Awake()
        {
            ValidateReferences();
            ValidateConfiguration();

            Hide();
        }

        private void OnDestroy()
        {
            ReleaseApplicationIcon();
        }

        internal void ApplyBranding(Texture2D texture)
        {
            ValidateReferences();

            if (_titleFontSizeMax <= 0f)
            {
                _titleFontSizeMax = Mathf.Max(
                    1f,
                    nameText.enableAutoSizing ? nameText.fontSizeMax : nameText.fontSize);
            }

            nameText.richText = false;
            nameText.enableAutoSizing = true;
            nameText.fontSizeMax = _titleFontSizeMax;
            nameText.fontSizeMin = Mathf.Min(18f, _titleFontSizeMax);
            nameText.overflowMode = TextOverflowModes.Ellipsis;
            nameText.text = Application.productName;

            if (_applicationIconSprite != null &&
                _applicationIconSprite.texture != texture)
            {
                ReleaseApplicationIcon();
            }

            if (texture != null && _applicationIconSprite == null)
            {
                // FullRect does not require readable texture pixels or an imported Sprite.
                _applicationIconSprite = Sprite.Create(
                    texture,
                    new Rect(0f, 0f, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f),
                    100f,
                    0,
                    SpriteMeshType.FullRect);
                _applicationIconSprite.name = "Splash Application Icon";
                _applicationIconSprite.hideFlags = HideFlags.DontSave;
            }

            iconImage.overrideSprite = null;
            iconImage.sprite = _applicationIconSprite;
            iconImage.type = Image.Type.Simple;
            iconImage.color = Color.white;
            iconImage.preserveAspect = true;
            iconImage.enabled = _applicationIconSprite != null;
        }

        private void ReleaseApplicationIcon()
        {
            Sprite ownedSprite = _applicationIconSprite;
            _applicationIconSprite = null;
            if (ownedSprite == null)
            {
                return;
            }

            if (iconImage != null && iconImage.sprite == ownedSprite)
            {
                iconImage.sprite = null;
            }

            if (Application.isPlaying)
            {
                Destroy(ownedSprite);
            }
            else
            {
                DestroyImmediate(ownedSprite);
            }
        }

        public void Show()
        {
            gameObject.SetActive(true);
            ApplyEnteredState();
        }

        public void Hide()
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            SetGraphicAlpha(iconImage, 0f);

            SetGraphicAlpha(nameText, 0f);

            gameObject.SetActive(false);
        }

        public UniTask PlayEnterAsync(CancellationToken cancellationToken = default) => PlayEnterAsync(cancellationToken, CancellationToken.None);

        internal async UniTask PlayEnterAsync(CancellationToken cancellationToken, CancellationToken lifetimeToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            lifetimeToken.ThrowIfCancellationRequested();
            CancellationToken destroyToken = this.GetCancellationTokenOnDestroy();
            using (CancellationTokenSource operationSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, lifetimeToken, destroyToken))
            {
                CancellationToken operationToken = operationSource.Token;
                operationToken.ThrowIfCancellationRequested();

                var delays = ValidateEnterConfiguration();
                operationToken.ThrowIfCancellationRequested();
                try
                {
                    gameObject.SetActive(true);
                    operationToken.ThrowIfCancellationRequested();
                    ApplyEnterInitialState();

                    await SplashAnimationExecution.RunAsync(
                        token => AnimateCanvasAsync(0f, 1f, backgroundEnterDuration, token),
                        token => AnimateGraphicAsync(iconImage, iconTransform, iconStartScale, 1f, 0f, 1f,
                            iconEnterDuration, delays.Icon, token),
                        token => AnimateGraphicAsync(nameText, nameTransform, nameStartScale, 1f, 0f, 1f,
                            nameEnterDuration, delays.Name, token),
                        operationToken);

                    operationToken.ThrowIfCancellationRequested();
                    ApplyEnteredState();
                }
                catch
                {
                    RestoreVisibleState(destroyToken, lifetimeToken);
                    throw;
                }
            }
        }

        public UniTask PlayExitAsync(CancellationToken cancellationToken = default) => PlayExitAsync(cancellationToken, CancellationToken.None);

        internal async UniTask PlayExitAsync(CancellationToken cancellationToken, CancellationToken lifetimeToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            lifetimeToken.ThrowIfCancellationRequested();
            CancellationToken destroyToken = this.GetCancellationTokenOnDestroy();
            using (CancellationTokenSource operationSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, lifetimeToken, destroyToken))
            {
                CancellationToken operationToken = operationSource.Token;
                operationToken.ThrowIfCancellationRequested();
                if (!gameObject.activeSelf)
                {
                    return;
                }

                var delays = ValidateExitConfiguration();
                operationToken.ThrowIfCancellationRequested();
                try
                {
                    await SplashAnimationExecution.RunAsync(
                        token => AnimateCanvasAsync(canvasGroup.alpha, 0f, backgroundExitDuration, token),
                        token => AnimateGraphicAsync(iconImage, iconTransform, iconTransform.localScale.x, iconExitScale,
                            GetGraphicAlpha(iconImage), 0f, iconExitDuration, delays.Icon, token),
                        token => AnimateGraphicAsync(nameText, nameTransform, nameTransform.localScale.x, nameExitScale,
                            GetGraphicAlpha(nameText), 0f, nameExitDuration, delays.Name, token),
                        operationToken);

                    operationToken.ThrowIfCancellationRequested();
                    Hide();
                }
                catch
                {
                    RestoreVisibleState(destroyToken, lifetimeToken);
                    throw;
                }
            }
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

                ApplyEnteredState();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private void ApplyEnterInitialState()
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = true;

            SetGraphicAlpha(iconImage, 0f);

            SetGraphicAlpha(nameText, 0f);

            iconTransform.localScale = Vector3.one * iconStartScale;

            nameTransform.localScale = Vector3.one * nameStartScale;
        }

        private void ApplyEnteredState()
        {
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = true;

            SetGraphicAlpha(iconImage, 1f);

            SetGraphicAlpha(nameText, 1f);

            iconTransform.localScale = Vector3.one;

            nameTransform.localScale = Vector3.one;
        }

        private async UniTask AnimateCanvasAsync(float from, float to, float duration, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (duration <= 0f)
            {
                canvasGroup.alpha = to;

                return;
            }

            float elapsed = 0f;

            canvasGroup.alpha = from;

            while (elapsed < duration)
            {
                cancellationToken.ThrowIfCancellationRequested();

                elapsed += Time.unscaledDeltaTime;

                float progress = Mathf.Clamp01(elapsed / duration);

                float easedProgress = SmoothStep(progress);

                canvasGroup.alpha = Mathf.Lerp(from, to, easedProgress);

                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            canvasGroup.alpha = to;
        }

        private static async UniTask AnimateGraphicAsync(
            Graphic graphic,
            RectTransform target,
            float scaleFrom,
            float scaleTo,
            float alphaFrom,
            float alphaTo,
            float duration,
            TimeSpan delay,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SetGraphicAlpha(graphic, alphaFrom);

            target.localScale = Vector3.one * scaleFrom;

            if (delay > TimeSpan.Zero)
            {
                await UniTask.Delay(delay, DelayType.UnscaledDeltaTime, PlayerLoopTiming.Update, cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (duration <= 0f)
            {
                SetGraphicAlpha(graphic, alphaTo);

                target.localScale = Vector3.one * scaleTo;

                return;
            }

            float elapsed = 0f;

            while (elapsed < duration)
            {
                cancellationToken.ThrowIfCancellationRequested();

                elapsed += Time.unscaledDeltaTime;

                float progress = Mathf.Clamp01(elapsed / duration);

                float alphaProgress = SmoothStep(progress);

                float scaleProgress =
                    alphaTo > alphaFrom
                        ? EaseOutBack(progress)
                        : SmoothStep(progress);

                SetGraphicAlpha(graphic, Mathf.Lerp(alphaFrom, alphaTo, alphaProgress));

                target.localScale = Vector3.one * Mathf.LerpUnclamped(scaleFrom, scaleTo, scaleProgress);

                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            SetGraphicAlpha(graphic, alphaTo);

            target.localScale = Vector3.one * scaleTo;
        }

        private void ValidateReferences()
        {
            if (canvasGroup == null)
            {
                throw new InvalidOperationException("Splash CanvasGroup is not assigned.");
            }

            if (iconImage == null)
            {
                throw new InvalidOperationException("Splash icon image is not assigned.");
            }

            if (nameText == null)
            {
                throw new InvalidOperationException("Splash name text is not assigned.");
            }

            if (iconTransform == null)
            {
                throw new InvalidOperationException("Splash icon transform is not assigned.");
            }

            if (nameTransform == null)
            {
                throw new InvalidOperationException("Splash name transform is not assigned.");
            }
        }

        private void ValidateConfiguration()
        {
            ValidateEnterConfiguration();
            ValidateExitConfiguration();
        }

        private (TimeSpan Icon, TimeSpan Name) ValidateEnterConfiguration()
        {
            ValidateNonNegative(backgroundEnterDuration, nameof(backgroundEnterDuration));
            ValidateNonNegative(iconEnterDuration, nameof(iconEnterDuration));
            ValidateNonNegative(nameEnterDuration, nameof(nameEnterDuration));
            ValidateNonNegative(iconStartScale, nameof(iconStartScale));
            ValidateNonNegative(nameStartScale, nameof(nameStartScale));
            return (ValidateDelay(iconEnterDelay, nameof(iconEnterDelay)), ValidateDelay(nameEnterDelay, nameof(nameEnterDelay)));
        }

        private (TimeSpan Icon, TimeSpan Name) ValidateExitConfiguration()
        {
            ValidateNonNegative(backgroundExitDuration, nameof(backgroundExitDuration));
            ValidateNonNegative(iconExitDuration, nameof(iconExitDuration));
            ValidateNonNegative(nameExitDuration, nameof(nameExitDuration));
            ValidateNonNegative(iconExitScale, nameof(iconExitScale));
            ValidateNonNegative(nameExitScale, nameof(nameExitScale));
            return (ValidateDelay(iconExitDelay, nameof(iconExitDelay)), ValidateDelay(nameExitDelay, nameof(nameExitDelay)));
        }

        private static TimeSpan ValidateDelay(float seconds, string fieldName)
        {
            ValidateNonNegative(seconds, fieldName);
            TimeSpan delay;
            try
            {
                delay = TimeSpan.FromSeconds(seconds);
            }
            catch (OverflowException exception)
            {
                throw new InvalidOperationException($"Splash field '{fieldName}' exceeds the supported TimeSpan range.", exception);
            }

            if (seconds > 0f && delay == TimeSpan.Zero)
            {
                throw new InvalidOperationException($"Splash field '{fieldName}' is too small to represent as a non-zero TimeSpan.");
            }

            return delay;
        }

        private static void ValidateNonNegative(float value, string fieldName)
        {
            if (float.IsNaN(value) ||
                float.IsInfinity(value) ||
                value < 0f)
            {
                throw new InvalidOperationException($"Splash field '{fieldName}' must be a finite, non-negative value.");
            }
        }

        private static void SetGraphicAlpha(Graphic graphic, float alpha)
        {
            graphic.canvasRenderer.SetAlpha(Mathf.Clamp01(alpha));
        }

        private static float GetGraphicAlpha(Graphic graphic)
        {
            return graphic.canvasRenderer.GetAlpha();
        }

        private static float SmoothStep(float value)
        {
            return value * value * (3f - 2f * value);
        }

        private static float EaseOutBack(float value)
        {
            const float strength = 1.70158f;
            const float shiftedStrength = strength + 1f;

            float shiftedValue = value - 1f;

            return 1f + shiftedStrength * shiftedValue * shiftedValue * shiftedValue + strength * shiftedValue * shiftedValue;
        }
    }
}
