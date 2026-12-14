using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.Transition
{
    /// <summary>
    /// Transition visual that fades a canvas group.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnityCanvasGroupFadeTransitionVisual : UnityTransitionVisual
    {
        private const float MaximumFrameStepSeconds = 1f / 30f;
        private const float CoveredThreshold = 0.999f;

        [SerializeField]
        private CanvasGroup canvasGroup;

        [Tooltip("The opaque cover. It takes the Transition Config's overlay color; leave empty to keep its own.")]
        [SerializeField]
        private Graphic overlay;

        public CanvasGroup CanvasGroup => canvasGroup;
        public Graphic Overlay => overlay;
        public float Alpha => canvasGroup != null ? canvasGroup.alpha : 0f;
        public override bool IsCovered => canvasGroup != null && canvasGroup.alpha >= CoveredThreshold;

        public override UniTask CoverAsync(
            float duration,
            CancellationToken cancellationToken = default) => FadeAsync(1f, duration, cancellationToken);
        public override UniTask RevealAsync(
            float duration,
            CancellationToken cancellationToken = default) => FadeAsync(0f, duration, cancellationToken);
        public override void SetCoveredImmediate() => SetAlpha(canvasGroup, 1f);
        public override void SetRevealedImmediate() => SetAlpha(canvasGroup, 0f);

        public override void ApplyConfig(TransitionConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (overlay != null)
            {
                overlay.color = config.OverlayColor;
            }
        }

        public override void Validate()
        {
            if (canvasGroup == null)
            {
                throw new InvalidOperationException("Fade Transition Visual requires a CanvasGroup.");
            }

            bool belongsToVisual = canvasGroup.transform == transform || canvasGroup.transform.IsChildOf(transform);
            if (!belongsToVisual)
            {
                throw new InvalidOperationException("Fade Transition Visual CanvasGroup must belong to its hierarchy.");
            }

            if (overlay != null && overlay.transform != transform && !overlay.transform.IsChildOf(transform))
            {
                throw new InvalidOperationException("Fade Transition Visual overlay must belong to its hierarchy.");
            }
        }

        private async UniTask FadeAsync(float targetAlpha, float duration, CancellationToken cancellationToken)
        {
            ValidateDuration(duration);
            cancellationToken.ThrowIfCancellationRequested();
            await UniTask.SwitchToMainThread(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (this == null)
            {
                throw new InvalidOperationException("Fade transition visual has been destroyed.");
            }

            Validate();
            CanvasGroup group = canvasGroup;
            CancellationToken destroyToken = this.GetCancellationTokenOnDestroy();
            CancellationToken canvasDestroyToken = group.gameObject.GetCancellationTokenOnDestroy();
            using (CancellationTokenSource source = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken, destroyToken, canvasDestroyToken))
            {
                CancellationToken token = source.Token;
                EnsureFadeAvailable(group, token);
                float startAlpha = group.alpha;

                try
                {
                    await RunFadeAsync(group, startAlpha, targetAlpha, duration, token);
                }
                catch
                {
                    if (this != null && group != null && canvasGroup == group &&
                        !destroyToken.IsCancellationRequested && !canvasDestroyToken.IsCancellationRequested)
                    {
                        TryRestoreAlpha(group, startAlpha);
                    }

                    throw;
                }
            }
        }

        private async UniTask RunFadeAsync(
            CanvasGroup group,
            float startAlpha,
            float targetAlpha,
            float duration,
            CancellationToken token)
        {
            if (duration > 0f && !Mathf.Approximately(startAlpha, targetAlpha))
            {
                float elapsed = 0f;

                while (elapsed < duration)
                {
                    EnsureFadeAvailable(group, token);
                    // A hitch must not consume the entire fade duration.
                    elapsed += Mathf.Min(Time.unscaledDeltaTime, MaximumFrameStepSeconds);
                    float progress = Mathf.Clamp01(elapsed / duration);
                    SetAlpha(group, Mathf.Lerp(startAlpha, targetAlpha, SmoothStep(progress)));
                    await UniTask.Yield(PlayerLoopTiming.Update, token);
                }
            }

            EnsureFadeAvailable(group, token);
            SetAlpha(group, targetAlpha);
        }

        private static void TryRestoreAlpha(CanvasGroup group, float alpha)
        {
            try
            {
                SetAlpha(group, alpha);
            }
            catch (Exception recoveryException)
            {
                Debug.LogException(recoveryException);
            }
        }

        private void EnsureFadeAvailable(CanvasGroup group, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (this == null || group == null || canvasGroup != group)
            {
                throw new InvalidOperationException("Fade transition presentation is no longer available.");
            }
        }

        private static void SetAlpha(CanvasGroup group, float alpha)
        {
            group.alpha = Mathf.Clamp01(alpha);
        }

        private static float SmoothStep(float value) => value * value * (3f - 2f * value);

        private static void ValidateDuration(float duration)
        {
            if (float.IsNaN(duration) || float.IsInfinity(duration) || duration < 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(duration),
                    duration,
                    "Transition duration must be finite and cannot be negative.");
            }
        }
    }
}
