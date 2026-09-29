using System;
using UnityEngine;

namespace Game.Splash
{
    [CreateAssetMenu(
        fileName = "SplashConfig",
        menuName = "Unity Architect/Splash/Splash Config")]
    public sealed class SplashConfig :
        ScriptableObject
    {
        [SerializeField]
        private bool enabled = true;

        [Min(0f)]
        [Tooltip(
            "Minimum time the splash remains fully visible after its enter animation.")]
        [SerializeField]
        private float minimumDisplayDuration;

        // Derived from Player Settings by the Editor before Play/build.
        [HideInInspector]
        [SerializeField]
        private Texture2D applicationIcon;

        internal Texture2D ApplicationIcon =>
            applicationIcon;

        public bool Enabled =>
            enabled;

        public float MinimumDisplayDuration =>
            minimumDisplayDuration;

        public void Validate()
        {
            if (float.IsNaN(minimumDisplayDuration) ||
                float.IsInfinity(minimumDisplayDuration) ||
                minimumDisplayDuration < 0f)
            {
                throw new InvalidOperationException(
                    "Minimum splash duration must be a finite, non-negative value.");
            }
        }
    }
}
