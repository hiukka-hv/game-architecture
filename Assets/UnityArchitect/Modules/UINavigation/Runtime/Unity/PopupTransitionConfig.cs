using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    /// <summary>
    /// The popup transition a game shares. Supply it in the game's feature set configs; every
    /// <see cref="UnityUIPopupNavigationTransition"/> uses it except for the fields a popup overrides.
    /// </summary>
    [CreateAssetMenu(fileName = "PopupTransitionConfig", menuName = "Unity Architect/UI Navigation/Popup Transition Config")]
    public sealed class PopupTransitionConfig : ScriptableObject
    {
        [SerializeField]
        private PopupTransitionSettings settings = PopupTransitionSettings.Default;

        public PopupTransitionSettings Settings => settings;

        public void Validate() => settings.Validate($"Popup transition config '{name}'");

        internal static PopupTransitionConfig Create(PopupTransitionSettings settings)
        {
            var config = CreateInstance<PopupTransitionConfig>();
            config.settings = settings;
            return config;
        }
    }
}
