using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.UINavigation;

namespace Game.Bootstrap
{
    /// <summary>Popup catalogs a feature set adds to the UI Navigation of one scene it does not own.</summary>
    [Serializable]
    public sealed class ScenePopupCatalogs
    {
        [Tooltip("The scene whose UI Navigation opens these popups, for example the template's Gameplay scene.")]
        [SerializeField]
        private GameScene scene;

        [SerializeField]
        private UINavigationCatalog[] catalogs = Array.Empty<UINavigationCatalog>();

        public GameScene Scene => scene;

        public IReadOnlyList<UINavigationCatalog> Catalogs => catalogs ?? Array.Empty<UINavigationCatalog>();
    }
}
