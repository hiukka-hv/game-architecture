using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    /// <summary>
    /// Navigation transition that slides a panel in from one screen edge and back out. When an
    /// <see cref="IUINavigationTransitionDriver"/> sits among the target's parents, the panel follows it while it
    /// drives and finishes the slide from where the finger let go.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnityUISlideNavigationTransition :
        UnityUINavigationTransition
    {
        public enum Edge
        {
            Top,
            Bottom,
        }

        [SerializeField, Tooltip("The panel that moves. Empty means the target's CanvasGroup object.")]
        private RectTransform panel;

        [SerializeField]
        private Edge edge = Edge.Top;

        [SerializeField, Min(0f)]
        private float enterDuration = 0.25f;

        [SerializeField, Min(0f)]
        private float exitDuration = 0.2f;

        private IUINavigationTransitionDriver _driver;
        private RectTransform _moving;
        private bool _shown;
        private bool _animating;
        private float _progress;

        /// <summary>How far the panel is shown: 0 hidden, 1 fully shown.</summary>
        public float Progress => _progress;

        public override async UniTask EnterAsync(CanvasGroup canvasGroup, CancellationToken cancellationToken = default)
        {
            Bind(Require(canvasGroup));
            canvasGroup.alpha = 1f;
            _shown = true;
            if (_driver != null)
            {
                // The finger may still hold the panel, or may have let it go before the popup finished loading.
                _progress = _driver.IsDriving ? _driver.Progress : _progress;
                Apply();
                if (!await _driver.WaitForReleaseAsync(cancellationToken))
                {
                    return;
                }
            }

            await SlideAsync(1f, enterDuration, cancellationToken);
        }

        public override async UniTask ExitAsync(CanvasGroup canvasGroup, CancellationToken cancellationToken = default)
        {
            Bind(Require(canvasGroup));
            _shown = false;
            await SlideAsync(0f, exitDuration, cancellationToken);
        }

        public override void Validate()
        {
            ValidateDuration(enterDuration, nameof(enterDuration));
            ValidateDuration(exitDuration, nameof(exitDuration));
        }

        /// <summary>Panel offset from its resting place, in its parent's units, for a progress and a panel size.</summary>
        public static float OffsetFor(Edge edge, float progress, float height)
        {
            float hidden = (1f - Mathf.Clamp01(progress)) * height;
            return edge == Edge.Top ? hidden : -hidden;
        }

        // Between Enter and Exit the finger may drag a shown panel; afterwards it settles back unless dismissed.
        private void LateUpdate()
        {
            if (_moving == null || !_shown || _animating)
            {
                return;
            }

            if (_driver != null && _driver.IsDriving)
            {
                _progress = _driver.Progress;
                Apply();
            }
            else if (_progress < 1f && (_driver == null || !_driver.IsClosing))
            {
                SlideAsync(1f, enterDuration, this.GetCancellationTokenOnDestroy()).Forget();
            }
        }

        private void Bind(CanvasGroup canvasGroup)
        {
            if (_moving == null)
            {
                _moving = panel != null ? panel : (RectTransform)canvasGroup.transform;
                _driver = GetComponentInParent<IUINavigationTransitionDriver>(true);
            }
        }

        private async UniTask SlideAsync(float target, float duration, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            float start = _progress;
            float length = duration * Mathf.Abs(target - start);
            _animating = true;
            try
            {
                float elapsed = 0f;
                while (elapsed < length)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(elapsed / length);
                    _progress = Mathf.Lerp(start, target, 1f - (1f - t) * (1f - t));
                    Apply();
                    await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
                }

                _progress = target;
                Apply();
            }
            finally
            {
                _animating = false;
            }
        }

        private void Apply()
        {
            float height = _moving.rect.height;
            Vector2 position = _moving.anchoredPosition;
            _moving.anchoredPosition = new Vector2(position.x, OffsetFor(edge, _progress, height));
        }

        private static CanvasGroup Require(CanvasGroup canvasGroup)
        {
            return canvasGroup != null
                ? canvasGroup
                : throw new ArgumentNullException(nameof(canvasGroup));
        }

        private static void ValidateDuration(float duration, string fieldName)
        {
            if (float.IsNaN(duration) || float.IsInfinity(duration) || duration < 0f)
            {
                throw new InvalidOperationException(
                    $"Navigation transition '{fieldName}' must be finite and cannot be negative.");
            }
        }
    }
}
