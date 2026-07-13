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
        [Min(0f)]
        [SerializeField]
        private float minimumDisplayDuration;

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
