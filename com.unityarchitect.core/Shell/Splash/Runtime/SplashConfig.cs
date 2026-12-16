using System;
using Game.Bootstrap;
using UnityEngine;

namespace Game.Splash
{
    [CreateAssetMenu(fileName = "SplashConfig", menuName = "Unity Architect/Splash/Splash Config")]
    public sealed class SplashConfig : ScriptableObject
    {
        [SerializeField]
        private bool enabled = true;

        [Min(0f)]
        [Tooltip("Minimum time the splash remains fully visible after its enter animation.")]
        [SerializeField]
        private float minimumDisplayDuration;

        [Tooltip("Splash screen prefab. Empty shows the shell's SplashScreen prefab.")]
        [SerializeField]
        [ScreenPrefab]
        private GameObject screenPrefab;

        // Derived from Player Settings by the Editor before Play/build.
        [HideInInspector]
        [SerializeField]
        private Texture2D applicationIcon;

        internal Texture2D ApplicationIcon => applicationIcon;
        public bool Enabled => enabled;
        public GameObject ScreenPrefab => screenPrefab;
        public float MinimumDisplayDuration => minimumDisplayDuration;

        public void Validate()
        {
            GetValidatedMinimumDisplayDuration();
        }

        internal TimeSpan GetValidatedMinimumDisplayDuration()
        {
            float seconds = minimumDisplayDuration;
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0f)
            {
                throw new InvalidOperationException("Minimum splash duration must be a finite, non-negative value.");
            }

            TimeSpan duration;
            try
            {
                duration = TimeSpan.FromSeconds(seconds);
            }
            catch (OverflowException exception)
            {
                throw new InvalidOperationException("Minimum splash duration exceeds the supported TimeSpan range.", exception);
            }

            if (seconds > 0f && duration == TimeSpan.Zero)
            {
                throw new InvalidOperationException("Minimum splash duration is too small to represent as a non-zero TimeSpan.");
            }

            return duration;
        }
    }
}
