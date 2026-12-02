using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Transition
{
    /// <summary>
    /// Project settings for transitions: cover and reveal durations and whether the app starts covered.
    /// </summary>
    [CreateAssetMenu(
        fileName = "TransitionConfig",
        menuName = "Unity Architect/Transition/Transition Config")]
    public sealed class TransitionConfig :
        ScriptableObject
    {
        [Header("Startup")]
        [SerializeField]
        private bool startCovered = true;

        [Header("Animation")]
        [Min(0f)]
        [SerializeField]
        private float coverDuration = 0.25f;

        [Min(0f)]
        [SerializeField]
        private float revealDuration = 0.35f;

        public bool StartCovered =>
            startCovered;

        public float CoverDuration =>
            coverDuration;

        public float RevealDuration =>
            revealDuration;

        public void Validate()
        {
            ValidateDuration(coverDuration, nameof(coverDuration));

            ValidateDuration(revealDuration, nameof(revealDuration));
        }

        private static void ValidateDuration(float duration, string fieldName)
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
