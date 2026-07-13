using System;
using UnityEngine;

namespace Game.Loading
{
    [CreateAssetMenu(
        fileName = "LoadingConfig",
        menuName = "Unity Architect/Loading/Loading Config")]
    public sealed class LoadingConfig :
        ScriptableObject
    {
        [Min(0f)]
        [SerializeField]
        private float minimumDisplayDuration;

        public float MinimumDisplayDuration =>
            minimumDisplayDuration;

        public void Validate()
        {
            if (minimumDisplayDuration < 0f)
            {
                throw new InvalidOperationException(
                    "Minimum loading duration cannot be negative.");
            }
        }
    }
}