using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    [DisallowMultipleComponent]
    public sealed class UnityCanvasGroupNavigationTransition :
        UnityUINavigationTransition
    {
        [SerializeField, Min(0f)]
        private float enterDuration = 0.2f;

        [SerializeField, Min(0f)]
        private float exitDuration = 0.15f;

        public override UniTask EnterAsync(
            CanvasGroup canvasGroup,
            CancellationToken cancellationToken = default)
        {
            return FadeAsync(
                Require(canvasGroup),
                1f,
                enterDuration,
                cancellationToken);
        }

        public override UniTask ExitAsync(
            CanvasGroup canvasGroup,
            CancellationToken cancellationToken = default)
        {
            return FadeAsync(
                Require(canvasGroup),
                0f,
                exitDuration,
                cancellationToken);
        }

        public override void Validate()
        {
            ValidateDuration(enterDuration, nameof(enterDuration));
            ValidateDuration(exitDuration, nameof(exitDuration));
        }

        private static async UniTask FadeAsync(
            CanvasGroup canvasGroup,
            float targetAlpha,
            float duration,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            float startAlpha = canvasGroup.alpha;

            if (duration <= 0f ||
                Mathf.Approximately(startAlpha, targetAlpha))
            {
                canvasGroup.alpha = targetAlpha;
                return;
            }

            float elapsed = 0f;

            while (elapsed < duration)
            {
                cancellationToken.ThrowIfCancellationRequested();
                elapsed += Time.unscaledDeltaTime;
                float progress = Mathf.Clamp01(elapsed / duration);
                canvasGroup.alpha = Mathf.Lerp(
                    startAlpha,
                    targetAlpha,
                    progress * progress * (3f - 2f * progress));

                await UniTask.Yield(
                    PlayerLoopTiming.Update,
                    cancellationToken);
            }

            canvasGroup.alpha = targetAlpha;
        }

        private static CanvasGroup Require(CanvasGroup canvasGroup)
        {
            return canvasGroup != null
                ? canvasGroup
                : throw new ArgumentNullException(nameof(canvasGroup));
        }

        private static void ValidateDuration(
            float duration,
            string fieldName)
        {
            if (float.IsNaN(duration) ||
                float.IsInfinity(duration) ||
                duration < 0f)
            {
                throw new InvalidOperationException(
                    $"Navigation transition '{fieldName}' must be finite and cannot be negative.");
            }
        }
    }
}
