using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Transition
{
    [DisallowMultipleComponent]
    public sealed class UnityCanvasGroupFadeTransitionVisual :
        UnityTransitionVisual
    {
        private const float MaximumFrameStepSeconds = 1f / 30f;

        private const float CoveredThreshold = 0.999f;

        [SerializeField]
        private CanvasGroup canvasGroup;

        public CanvasGroup CanvasGroup =>
            canvasGroup;

        public float Alpha =>
            canvasGroup != null
                ? canvasGroup.alpha
                : 0f;

        public override bool IsCovered =>
            canvasGroup != null &&
            canvasGroup.alpha >= CoveredThreshold;

        public override UniTask CoverAsync(
            float duration,
            CancellationToken cancellationToken = default)
        {
            return FadeAsync(
                1f,
                duration,
                cancellationToken);
        }

        public override UniTask RevealAsync(
            float duration,
            CancellationToken cancellationToken = default)
        {
            return FadeAsync(
                0f,
                duration,
                cancellationToken);
        }

        public override void SetCoveredImmediate()
        {
            SetAlpha(1f);
        }

        public override void SetRevealedImmediate()
        {
            SetAlpha(0f);
        }

        public override void Validate()
        {
            if (canvasGroup == null)
            {
                throw new InvalidOperationException(
                    "Fade Transition Visual requires a CanvasGroup.");
            }

            bool belongsToVisual =
                canvasGroup.transform == transform ||
                canvasGroup.transform.IsChildOf(transform);

            if (!belongsToVisual)
            {
                throw new InvalidOperationException(
                    "Fade Transition Visual CanvasGroup must belong to " +
                    "its hierarchy.");
            }
        }

        private async UniTask FadeAsync(
            float targetAlpha,
            float duration,
            CancellationToken cancellationToken)
        {
            ValidateDuration(duration);
            Validate();

            cancellationToken.ThrowIfCancellationRequested();
            await UniTask.SwitchToMainThread(cancellationToken);

            float startAlpha = canvasGroup.alpha;

            try
            {
                if (duration <= 0f ||
                    Mathf.Approximately(startAlpha, targetAlpha))
                {
                    SetAlpha(targetAlpha);
                    return;
                }

                float elapsed = 0f;

                while (elapsed < duration)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    // Cap one frame's step so a hitch just before the fade (scene
                    // activation, unloading unused assets) cannot consume the
                    // whole duration and turn the fade into a cut.
                    elapsed += Mathf.Min(
                        Time.unscaledDeltaTime,
                        MaximumFrameStepSeconds);

                    float progress =
                        Mathf.Clamp01(elapsed / duration);

                    SetAlpha(
                        Mathf.Lerp(
                            startAlpha,
                            targetAlpha,
                            SmoothStep(progress)));

                    await UniTask.Yield(
                        PlayerLoopTiming.Update,
                        cancellationToken);
                }

                SetAlpha(targetAlpha);
            }
            catch (OperationCanceledException)
            {
                await UniTask.SwitchToMainThread();
                SetAlpha(startAlpha);
                throw;
            }
        }

        private void SetAlpha(float alpha)
        {
            canvasGroup.alpha = Mathf.Clamp01(alpha);
        }

        private static float SmoothStep(float value)
        {
            return value * value * (3f - 2f * value);
        }

        private static void ValidateDuration(float duration)
        {
            if (float.IsNaN(duration) ||
                float.IsInfinity(duration) ||
                duration < 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(duration),
                    duration,
                    "Transition duration must be finite and cannot be " +
                    "negative.");
            }
        }
    }
}
