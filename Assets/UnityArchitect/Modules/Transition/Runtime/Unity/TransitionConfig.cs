using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Transition
{
    [CreateAssetMenu(
        fileName = "TransitionConfig",
        menuName = "Unity Architect/Transition/Transition Config")]
    public sealed class TransitionConfig :
        ScriptableObject
    {
        [Header("Startup")]
        [SerializeField]
        private bool startCovered;

        [Header("Animation")]
        [Min(0f)]
        [SerializeField]
        private float coverDuration;

        [Min(0f)]
        [SerializeField]
        private float revealDuration;

        public bool StartCovered =>
            startCovered;

        public float CoverDuration =>
            coverDuration;

        public float RevealDuration =>
            revealDuration;

        public void Validate()
        {
            ValidateDuration(
                coverDuration,
                nameof(coverDuration));

            ValidateDuration(
                revealDuration,
                nameof(revealDuration));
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
                    $"Transition duration '{fieldName}' must be finite and " +
                    "cannot be negative.");
            }
        }
    }
}
