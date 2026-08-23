using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation
{
    [AddComponentMenu("Unity Architect/Presentation/UGUI/Loading Spinner")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class UGuiLoadingSpinner : MonoBehaviour
    {
        [SerializeField]
        private RectTransform target;

        [SerializeField]
        private float degreesPerSecond = 240f;

        public RectTransform Target => target;
        public float DegreesPerSecond => degreesPerSecond;

        public void ValidateConfiguration()
        {
            EnsureTarget();
            if (float.IsNaN(degreesPerSecond) ||
                float.IsInfinity(degreesPerSecond))
            {
                throw new InvalidOperationException(
                    $"Loading spinner '{name}' speed must be finite.");
            }
        }

        internal void Tick(float unscaledDeltaTime)
        {
            ValidateConfiguration();
            if (unscaledDeltaTime < 0f ||
                float.IsNaN(unscaledDeltaTime) ||
                float.IsInfinity(unscaledDeltaTime))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(unscaledDeltaTime));
            }

            target.Rotate(
                0f,
                0f,
                -degreesPerSecond * unscaledDeltaTime,
                Space.Self);
        }

        private void Reset()
        {
            target = transform as RectTransform;
        }

        private void Update()
        {
            Tick(Time.unscaledDeltaTime);
        }

        private void EnsureTarget()
        {
            if (target == null)
            {
                target = transform as RectTransform;
            }

            if (target == null)
            {
                throw new InvalidOperationException(
                    $"Loading spinner '{name}' requires a RectTransform.");
            }
        }
    }
}
