using UnityEngine;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    public class UnityUINavigationScreen : UnityUINavigationTarget
    {
        [SerializeField]
        [Tooltip("Stable route for this resident scene screen.")]
        private string route;

        protected override string AuthoredRoute => route;

        public sealed override UINavigationLayer Layer =>
            UINavigationLayer.Screen;
    }
}
