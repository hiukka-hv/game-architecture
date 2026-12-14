using System;
using System.Collections;
using UnityEngine;

namespace Game.Persistent.ApplicationUi.InAppNotifications
{
    [DisallowMultipleComponent]
    public abstract class InAppNotificationMotion : MonoBehaviour
    {
        [SerializeField]
        private RectTransform layoutTarget;

        [SerializeField]
        private RectTransform motionTarget;

        [SerializeField]
        private CanvasGroup canvasGroup;

        [Header("Transition Timing")]
        [Min(0.01f)]
        [SerializeField]
        private float enterDurationSeconds;

        [Min(0.01f)]
        [SerializeField]
        private float exitDurationSeconds;

        [Header("Layout Reflow")]
        [Min(0.01f)]
        [SerializeField]
        private float reflowDurationSeconds;

        [SerializeField]
        private AnimationCurve reflowEasing;

        private Coroutine _transition;
        private Coroutine _reflow;
        private Vector2 _restingPosition;
        private Vector2 _motionOffset;
        private Vector2 _reflowOffset;
        private Vector2 _capturedLayoutPosition;
        private bool _hasRestingPosition;
        private bool _hasCapturedLayoutPosition;

        public bool IsAnimating =>
            _transition != null || _reflow != null;

        protected abstract Vector2 EnterOffset { get; }
        protected abstract Vector2 ExitOffset { get; }

        public void ValidateConfiguration()
        {
            if (layoutTarget == null)
            {
                throw new InvalidOperationException(
                    $"Notification motion '{name}' requires a layout target.");
            }

            if (motionTarget == null)
            {
                throw new InvalidOperationException(
                    $"Notification motion '{name}' requires a motion target.");
            }

            if (layoutTarget == motionTarget ||
                !motionTarget.IsChildOf(layoutTarget))
            {
                throw new InvalidOperationException(
                    $"Notification motion '{name}' must animate a child of " +
                    "its layout-controlled root.");
            }

            if (canvasGroup == null)
            {
                throw new InvalidOperationException(
                    $"Notification motion '{name}' requires a CanvasGroup.");
            }

            ValidateDuration(enterDurationSeconds, "Enter");
            ValidateDuration(exitDurationSeconds, "Exit");
            ValidateDuration(reflowDurationSeconds, "Reflow");
            ValidateCurve(reflowEasing, "Notification reflow");
            ValidateMotionConfiguration();
        }

        protected abstract float EvaluateEnter(float progress);
        protected abstract float EvaluateExit(float progress);
        protected abstract void ValidateMotionConfiguration();

        protected static void ValidateCurve(
            AnimationCurve curve,
            string label)
        {
            if (curve == null || curve.length == 0)
            {
                throw new InvalidOperationException(
                    $"{label} requires an authored easing curve.");
            }
        }

        internal void CaptureLayoutPosition()
        {
            _capturedLayoutPosition = layoutTarget.anchoredPosition;
            _hasCapturedLayoutPosition = true;
        }

        internal void PlayReflow()
        {
            if (!_hasCapturedLayoutPosition)
            {
                return;
            }

            Vector2 displacement =
                _capturedLayoutPosition - layoutTarget.anchoredPosition;
            _hasCapturedLayoutPosition = false;
            if (displacement.sqrMagnitude <= Mathf.Epsilon)
            {
                return;
            }

            ValidateConfiguration();
            StopReflow();
            EnsureRestingPosition();
            _reflowOffset += displacement;
            ApplyPosition();
            _reflow = StartCoroutine(AnimateReflow(_reflowOffset));
        }

        internal void PlayEnter()
        {
            ValidateConfiguration();
            StopTransition();
            EnsureRestingPosition();
            _motionOffset = EnterOffset;
            canvasGroup.alpha = 0f;
            ApplyPosition();
            _transition = StartCoroutine(
                AnimateTransition(
                    _motionOffset,
                    Vector2.zero,
                    0f,
                    1f,
                    enterDurationSeconds,
                    EvaluateEnter,
                    null));
        }

        internal void PlayExit(Action completed)
        {
            ValidateConfiguration();
            StopTransition();
            EnsureRestingPosition();
            _transition = StartCoroutine(
                AnimateTransition(
                    _motionOffset,
                    ExitOffset,
                    canvasGroup.alpha,
                    0f,
                    exitDurationSeconds,
                    EvaluateExit,
                    completed));
        }

        internal void ShowImmediate()
        {
            ValidateConfiguration();
            StopAnimations();
            EnsureRestingPosition();
            _motionOffset = Vector2.zero;
            _reflowOffset = Vector2.zero;
            canvasGroup.alpha = 1f;
            ApplyPosition();
        }

        internal void ResetForPool()
        {
            StopAnimations();
            EnsureRestingPosition();
            _motionOffset = Vector2.zero;
            _reflowOffset = Vector2.zero;
            _hasCapturedLayoutPosition = false;
            canvasGroup.alpha = 0f;
            ApplyPosition();
        }

        private IEnumerator AnimateTransition(
            Vector2 startOffset,
            Vector2 targetOffset,
            float startAlpha,
            float targetAlpha,
            float durationSeconds,
            Func<float, float> evaluate,
            Action completed)
        {
            float elapsed = 0f;
            while (elapsed < durationSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float progress = Mathf.Clamp01(elapsed / durationSeconds);
                float easedProgress = evaluate(progress);
                _motionOffset = Vector2.LerpUnclamped(
                    startOffset,
                    targetOffset,
                    easedProgress);
                canvasGroup.alpha = Mathf.LerpUnclamped(
                    startAlpha,
                    targetAlpha,
                    easedProgress);
                ApplyPosition();
                yield return null;
            }

            _motionOffset = targetOffset;
            canvasGroup.alpha = targetAlpha;
            ApplyPosition();
            _transition = null;
            completed?.Invoke();
        }

        private IEnumerator AnimateReflow(Vector2 startOffset)
        {
            float elapsed = 0f;
            while (elapsed < reflowDurationSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float progress = Mathf.Clamp01(
                    elapsed / reflowDurationSeconds);
                float easedProgress = reflowEasing.Evaluate(progress);
                _reflowOffset = Vector2.LerpUnclamped(
                    startOffset,
                    Vector2.zero,
                    easedProgress);
                ApplyPosition();
                yield return null;
            }

            _reflowOffset = Vector2.zero;
            ApplyPosition();
            _reflow = null;
        }

        private void EnsureRestingPosition()
        {
            if (_hasRestingPosition)
            {
                return;
            }

            _restingPosition = motionTarget.anchoredPosition;
            _hasRestingPosition = true;
        }

        private void ApplyPosition()
        {
            motionTarget.anchoredPosition =
                _restingPosition + _motionOffset + _reflowOffset;
        }

        private void OnDisable()
        {
            StopAnimations();
        }

        private void StopAnimations()
        {
            StopTransition();
            StopReflow();
        }

        private void StopTransition()
        {
            if (_transition == null)
            {
                return;
            }

            StopCoroutine(_transition);
            _transition = null;
        }

        private void StopReflow()
        {
            if (_reflow == null)
            {
                return;
            }

            StopCoroutine(_reflow);
            _reflow = null;
        }

        private static void ValidateDuration(float value, string label)
        {
            if (float.IsNaN(value) ||
                float.IsInfinity(value) ||
                value <= 0f)
            {
                throw new InvalidOperationException(
                    $"{label} notification motion duration must be finite " +
                    "and greater than zero.");
            }
        }
    }
}
