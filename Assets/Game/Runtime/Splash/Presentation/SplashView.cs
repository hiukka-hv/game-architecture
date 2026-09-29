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
    public sealed class SplashView :
        MonoBehaviour,
        IView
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

            canvasGroup.alpha = 1f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = true;

            SetGraphicAlpha(
                iconImage,
                1f);

            SetGraphicAlpha(
                nameText,
                1f);

            iconTransform.localScale =
                Vector3.one;

            nameTransform.localScale =
                Vector3.one;
        }

        public void Hide()
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            SetGraphicAlpha(
                iconImage,
                0f);

            SetGraphicAlpha(
                nameText,
                0f);

            gameObject.SetActive(false);
        }

        public async UniTask PlayEnterAsync(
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

                    ApplyEnterInitialState();

                    await UniTask.WhenAll(
                        AnimateCanvasAsync(
                            0f,
                            1f,
                            backgroundEnterDuration,
                            operationSource.Token),
                        AnimateGraphicAsync(
                            iconImage,
                            iconTransform,
                            iconStartScale,
                            1f,
                            0f,
                            1f,
                            iconEnterDuration,
                            iconEnterDelay,
                            operationSource.Token),
                        AnimateGraphicAsync(
                            nameText,
                            nameTransform,
                            nameStartScale,
                            1f,
                            0f,
                            1f,
                            nameEnterDuration,
                            nameEnterDelay,
                            operationSource.Token));

                    ApplyEnteredState();
                }
                catch
                {
                    RestoreVisibleState();
                    throw;
                }
            }
        }

        public async UniTask PlayExitAsync(
            CancellationToken cancellationToken = default)
        {
            if (!gameObject.activeSelf)
            {
                return;
            }

            using (CancellationTokenSource operationSource =
                   CancellationTokenSource.CreateLinkedTokenSource(
                       cancellationToken,
                       this.GetCancellationTokenOnDestroy()))
            {
                try
                {
                    await UniTask.WhenAll(
                        AnimateCanvasAsync(
                            canvasGroup.alpha,
                            0f,
                            backgroundExitDuration,
                            operationSource.Token),
                        AnimateGraphicAsync(
                            iconImage,
                            iconTransform,
                            iconTransform.localScale.x,
                            iconExitScale,
                            GetGraphicAlpha(iconImage),
                            0f,
                            iconExitDuration,
                            iconExitDelay,
                            operationSource.Token),
                        AnimateGraphicAsync(
                            nameText,
                            nameTransform,
                            nameTransform.localScale.x,
                            nameExitScale,
                            GetGraphicAlpha(nameText),
                            0f,
                            nameExitDuration,
                            nameExitDelay,
                            operationSource.Token));

                    Hide();
                }
                catch
                {
                    RestoreVisibleState();
                    throw;
                }
            }
        }

        private void RestoreVisibleState()
        {
            if (this == null)
            {
                return;
            }

            Show();
        }

        private void ApplyEnterInitialState()
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = true;

            SetGraphicAlpha(
                iconImage,
                0f);

            SetGraphicAlpha(
                nameText,
                0f);

            iconTransform.localScale =
                Vector3.one * iconStartScale;

            nameTransform.localScale =
                Vector3.one * nameStartScale;
        }

        private void ApplyEnteredState()
        {
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = true;

            SetGraphicAlpha(
                iconImage,
                1f);

            SetGraphicAlpha(
                nameText,
                1f);

            iconTransform.localScale =
                Vector3.one;

            nameTransform.localScale =
                Vector3.one;
        }

        private async UniTask AnimateCanvasAsync(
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

            canvasGroup.alpha = from;

            while (elapsed < duration)
            {
                cancellationToken.ThrowIfCancellationRequested();

                elapsed +=
                    Time.unscaledDeltaTime;

                float progress =
                    Mathf.Clamp01(
                        elapsed / duration);

                float easedProgress =
                    SmoothStep(progress);

                canvasGroup.alpha =
                    Mathf.Lerp(
                        from,
                        to,
                        easedProgress);

                await UniTask.Yield(
                    PlayerLoopTiming.Update,
                    cancellationToken);
            }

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
            float delay,
            CancellationToken cancellationToken)
        {
            SetGraphicAlpha(
                graphic,
                alphaFrom);

            target.localScale =
                Vector3.one * scaleFrom;

            if (delay > 0f)
            {
                await UniTask.Delay(
                    TimeSpan.FromSeconds(delay),
                    DelayType.UnscaledDeltaTime,
                    PlayerLoopTiming.Update,
                    cancellationToken);
            }

            if (duration <= 0f)
            {
                SetGraphicAlpha(
                    graphic,
                    alphaTo);

                target.localScale =
                    Vector3.one * scaleTo;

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

                float alphaProgress =
                    SmoothStep(progress);

                float scaleProgress =
                    alphaTo > alphaFrom
                        ? EaseOutBack(progress)
                        : SmoothStep(progress);

                SetGraphicAlpha(
                    graphic,
                    Mathf.Lerp(
                        alphaFrom,
                        alphaTo,
                        alphaProgress));

                target.localScale =
                    Vector3.one *
                    Mathf.LerpUnclamped(
                        scaleFrom,
                        scaleTo,
                        scaleProgress);

                await UniTask.Yield(
                    PlayerLoopTiming.Update,
                    cancellationToken);
            }

            SetGraphicAlpha(
                graphic,
                alphaTo);

            target.localScale =
                Vector3.one * scaleTo;
        }

        private void ValidateReferences()
        {
            if (canvasGroup == null)
            {
                throw new InvalidOperationException(
                    "Splash CanvasGroup is not assigned.");
            }

            if (iconImage == null)
            {
                throw new InvalidOperationException(
                    "Splash icon image is not assigned.");
            }

            if (nameText == null)
            {
                throw new InvalidOperationException(
                    "Splash name text is not assigned.");
            }

            if (iconTransform == null)
            {
                throw new InvalidOperationException(
                    "Splash icon transform is not assigned.");
            }

            if (nameTransform == null)
            {
                throw new InvalidOperationException(
                    "Splash name transform is not assigned.");
            }
        }

        private void ValidateConfiguration()
        {
            ValidateNonNegative(
                backgroundEnterDuration,
                nameof(backgroundEnterDuration));

            ValidateNonNegative(
                iconEnterDuration,
                nameof(iconEnterDuration));

            ValidateNonNegative(
                nameEnterDuration,
                nameof(nameEnterDuration));

            ValidateNonNegative(
                iconEnterDelay,
                nameof(iconEnterDelay));

            ValidateNonNegative(
                nameEnterDelay,
                nameof(nameEnterDelay));

            ValidateNonNegative(
                iconStartScale,
                nameof(iconStartScale));

            ValidateNonNegative(
                nameStartScale,
                nameof(nameStartScale));

            ValidateNonNegative(
                backgroundExitDuration,
                nameof(backgroundExitDuration));

            ValidateNonNegative(
                iconExitDuration,
                nameof(iconExitDuration));

            ValidateNonNegative(
                nameExitDuration,
                nameof(nameExitDuration));

            ValidateNonNegative(
                iconExitDelay,
                nameof(iconExitDelay));

            ValidateNonNegative(
                nameExitDelay,
                nameof(nameExitDelay));

            ValidateNonNegative(
                iconExitScale,
                nameof(iconExitScale));

            ValidateNonNegative(
                nameExitScale,
                nameof(nameExitScale));
        }

        private static void ValidateNonNegative(
            float value,
            string fieldName)
        {
            if (float.IsNaN(value) ||
                float.IsInfinity(value) ||
                value < 0f)
            {
                throw new InvalidOperationException(
                    $"Splash field '{fieldName}' must be a finite, non-negative value.");
            }
        }

        private static void SetGraphicAlpha(
            Graphic graphic,
            float alpha)
        {
            graphic.canvasRenderer.SetAlpha(
                Mathf.Clamp01(alpha));
        }

        private static float GetGraphicAlpha(
            Graphic graphic)
        {
            return graphic.canvasRenderer.GetAlpha();
        }

        private static float SmoothStep(
            float value)
        {
            return value *
                   value *
                   (3f - 2f * value);
        }

        private static float EaseOutBack(
            float value)
        {
            const float strength = 1.70158f;
            const float shiftedStrength =
                strength + 1f;

            float shiftedValue =
                value - 1f;

            return 1f +
                   shiftedStrength *
                   shiftedValue *
                   shiftedValue *
                   shiftedValue +
                   strength *
                   shiftedValue *
                   shiftedValue;
        }
    }
}
