using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation
{
    [CreateAssetMenu(
        fileName = "ActionButtonMotionConfig",
        menuName = "Unity Architect/Presentation/UGUI/Action Button Motion")]
    public sealed class UGuiActionButtonMotionConfig : ScriptableObject
    {
        [SerializeField]
        [Min(1f)]
        private float highlightedScale = 1.02f;

        [SerializeField]
        [Range(0.5f, 1f)]
        private float pressedScale = 0.96f;

        [SerializeField]
        [Min(1f)]
        private float releaseOvershootScale = 1.03f;

        [SerializeField]
        [Min(0.01f)]
        private float transitionDuration = 0.08f;

        [SerializeField]
        [Min(0.01f)]
        private float releaseDuration = 0.12f;

        [SerializeField]
        [Min(0f)]
        private float highlightedBrightness = 1.08f;

        [SerializeField]
        [Min(0f)]
        private float pressedBrightness = 0.86f;

        [SerializeField]
        [Range(0f, 1f)]
        private float busyBrightness = 0.9f;

        [SerializeField]
        [Range(0f, 1f)]
        private float disabledAlpha = 0.45f;

        public float HighlightedScale => highlightedScale;
        public float PressedScale => pressedScale;
        public float ReleaseOvershootScale => releaseOvershootScale;
        public float TransitionDuration => transitionDuration;
        public float ReleaseDuration => releaseDuration;
        public float HighlightedBrightness => highlightedBrightness;
        public float PressedBrightness => pressedBrightness;
        public float BusyBrightness => busyBrightness;
        public float DisabledAlpha => disabledAlpha;

        public void Validate()
        {
            ValidateFiniteAtLeast(highlightedScale, 1f, nameof(highlightedScale));
            ValidateFiniteRange(pressedScale, 0.5f, 1f, nameof(pressedScale));
            ValidateFiniteAtLeast(
                releaseOvershootScale,
                1f,
                nameof(releaseOvershootScale));
            ValidateFinitePositive(
                transitionDuration,
                nameof(transitionDuration));
            ValidateFinitePositive(releaseDuration, nameof(releaseDuration));
            ValidateFiniteAtLeast(
                highlightedBrightness,
                0f,
                nameof(highlightedBrightness));
            ValidateFiniteAtLeast(
                pressedBrightness,
                0f,
                nameof(pressedBrightness));
            ValidateFiniteRange(
                busyBrightness,
                0f,
                1f,
                nameof(busyBrightness));
            ValidateFiniteRange(disabledAlpha, 0f, 1f, nameof(disabledAlpha));
        }

        private static void ValidateFinitePositive(
            float value,
            string fieldName)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f)
            {
                throw new InvalidOperationException(
                    $"Action button motion field '{fieldName}' must be a " +
                    "positive finite value.");
            }
        }

        private static void ValidateFiniteAtLeast(
            float value,
            float minimum,
            string fieldName)
        {
            if (float.IsNaN(value) ||
                float.IsInfinity(value) ||
                value < minimum)
            {
                throw new InvalidOperationException(
                    $"Action button motion field '{fieldName}' must be a " +
                    $"finite value greater than or equal to {minimum}.");
            }
        }

        private static void ValidateFiniteRange(
            float value,
            float minimum,
            float maximum,
            string fieldName)
        {
            if (float.IsNaN(value) ||
                float.IsInfinity(value) ||
                value < minimum ||
                value > maximum)
            {
                throw new InvalidOperationException(
                    $"Action button motion field '{fieldName}' must be a " +
                    $"finite value between {minimum} and {maximum}.");
            }
        }
    }
}
