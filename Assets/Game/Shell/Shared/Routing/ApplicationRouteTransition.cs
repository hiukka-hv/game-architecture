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

        public ApplicationRoute FromRoute => fromRoute;
        public ApplicationRoute ToRoute => toRoute;
        public GameScene LoadingScene => loadingScene;
    }
}
