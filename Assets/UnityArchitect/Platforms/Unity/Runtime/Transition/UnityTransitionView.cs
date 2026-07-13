using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Transition
{
    [DisallowMultipleComponent]
    public sealed class UnityTransitionView : MonoBehaviour
    {
        private const float CoveredThreshold = 0.999f;
        private const float InteractionThreshold = 0.001f;

        [SerializeField]
        private CanvasGroup canvasGroup;

        private bool _initialized;

        public float Alpha
        {
            get
            {
                EnsureInitialized();

                return canvasGroup.alpha;
            }
        }

        public bool IsCovered =>
            _initialized &&
            canvasGroup.alpha >= CoveredThreshold;

        internal void Initialize(
            bool startCovered)
        {
            if (_initialized)
            {
                throw new InvalidOperationException(
                    "Unity transition view has already been initialized.");
            }

            if (canvasGroup == null)
            {
                throw new InvalidOperationException(
                    "Transition CanvasGroup is not assigned.");
            }

            _initialized = true;

            SetAlpha(
                startCovered
                    ? 1f
                    : 0f);
        }

        internal void SetAlpha(
            float alpha)
        {
            EnsureInitialized();

            float normalizedAlpha =
                Mathf.Clamp01(alpha);

            canvasGroup.alpha =
                normalizedAlpha;

            bool blocksInput =
                normalizedAlpha > InteractionThreshold;

            canvasGroup.interactable =
                blocksInput;

            canvasGroup.blocksRaycasts =
                blocksInput;
        }

        private void EnsureInitialized()
        {
            if (!_initialized)
            {
                throw new InvalidOperationException(
                    "Unity transition view has not been initialized.");
            }
        }
    }
}