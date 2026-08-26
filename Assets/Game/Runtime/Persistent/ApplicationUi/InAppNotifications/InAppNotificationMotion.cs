using System;
using System.Collections;
using UnityEngine;

namespace Game.Persistent.ApplicationUi.InAppNotifications
{
    [DisallowMultipleComponent]
    public sealed class InAppNotificationMotion : MonoBehaviour
    {
        [SerializeField]
        private RectTransform motionTarget;

        [SerializeField]
        private CanvasGroup canvasGroup;

        [Header("Authored Motion")]
        [SerializeField]
        private Vector2 enterOffset;

        [SerializeField]
        private Vector2 exitOffset;

        [Min(0.01f)]
        [SerializeField]
        private float enterDurationSeconds;

        [Min(0.01f)]
        [SerializeField]
        private float exitDurationSeconds;

        [SerializeField]
        private AnimationCurve easing;

        private Coroutine _transition;
        private Vector2 _restingPosition;
        private bool _hasRestingPosition;

        public bool IsAnimating => _transition != null;

        public void ValidateConfiguration()
        {
            if (motionTarget == null)
            {
                throw new InvalidOperationException(
                    $"Notification motion '{name}' requires a motion target.");
            }

            if (canvasGroup == null)
            {
                throw new InvalidOperationException(
                    $"Notification motion '{name}' requires a CanvasGroup.");
            }

            ValidateDuration(enterDurationSeconds, "Enter");
            ValidateDuration(exitDurationSeconds, "Exit");

            if (easing == null || easing.length == 0)
            {
                throw new InvalidOperationException(
                    $"Notification motion '{name}' requires an authored " +
                    "easing curve.");
            }
        }

        internal void PlayEnter()
        {
            ValidateConfiguration();
            StopTransition();
            _restingPosition = motionTarget.anchoredPosition;
            _hasRestingPosition = true;
            Vector2 startPosition = _restingPosition + enterOffset;
            motionTarget.anchoredPosition = startPosition;
            canvasGroup.alpha = 0f;
            _transition = StartCoroutine(
                Animate(
                    startPosition,
                    _restingPosition,
                    0f,
                    1f,
                    enterDurationSeconds,
                    null));
        }

        internal void PlayExit(Action completed)
        {
            ValidateConfiguration();
            StopTransition();
            EnsureRestingPosition();
            Vector2 startPosition = motionTarget.anchoredPosition;
            Vector2 targetPosition = _restingPosition + exitOffset;
            _transition = StartCoroutine(
                Animate(
                    startPosition,
                    targetPosition,
                    canvasGroup.alpha,
                    0f,
                    exitDurationSeconds,
                    completed));
        }

        internal void ShowImmediate()
        {
            ValidateConfiguration();
            StopTransition();
            _restingPosition = motionTarget.anchoredPosition;
            _hasRestingPosition = true;
            canvasGroup.alpha = 1f;
        }

        internal void ResetForPool()
        {
            StopTransition();
            EnsureRestingPosition();
            canvasGroup.alpha = 0f;
            motionTarget.anchoredPosition = _restingPosition;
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

        private IEnumerator Animate(
            Vector2 startPosition,
            Vector2 targetPosition,
            float startAlpha,
            float targetAlpha,
            float durationSeconds,
            Action completed)
        {
            float elapsed = 0f;
            while (elapsed < durationSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float progress = Mathf.Clamp01(elapsed / durationSeconds);
                float easedProgress = easing.Evaluate(progress);
                motionTarget.anchoredPosition = Vector2.LerpUnclamped(
                    startPosition,
                    targetPosition,
                    easedProgress);
                canvasGroup.alpha = Mathf.LerpUnclamped(
                    startAlpha,
                    targetAlpha,
                    easedProgress);
                yield return null;
            }

            motionTarget.anchoredPosition = targetPosition;
            canvasGroup.alpha = targetAlpha;
            _transition = null;
            completed?.Invoke();
        }

        private void OnDisable()
        {
            StopTransition();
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
