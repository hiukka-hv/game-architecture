using System;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.ApplicationRouting
{
    [Serializable]
    public sealed class ApplicationRouteTransition
    {
        [SerializeField]
        private ApplicationRoute fromRoute;

        [SerializeField]
        private ApplicationRoute toRoute;

        [Tooltip("Optional loading scene override. None uses the existing transition-only flow.")]
        [SerializeField]
        private GameScene loadingScene;

        [Tooltip("Use this pair's own cover and reveal times instead of the Transition Config's. " +
                 "With a loading scene the loading screen's own fade times apply.")]
        [SerializeField]
        private bool customTiming;

        [Tooltip("Seconds the cover takes to close over the source route; 0 cuts at once.")]
        [Min(0f)]
        [SerializeField]
        private float coverDuration = 0.25f;

        [Tooltip("Seconds the cover takes to open over the target route; 0 cuts at once.")]
        [Min(0f)]
        [SerializeField]
        private float revealDuration = 0.35f;

        public ApplicationRoute FromRoute => fromRoute;
        public ApplicationRoute ToRoute => toRoute;
        public GameScene LoadingScene => loadingScene;

        /// <summary>True when the pair uses its own <see cref="CoverDuration"/> and <see cref="RevealDuration"/>.</summary>
        public bool CustomTiming => customTiming;
        public float CoverDuration => coverDuration;
        public float RevealDuration => revealDuration;
    }
}
