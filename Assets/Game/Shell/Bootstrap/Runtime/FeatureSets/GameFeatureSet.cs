using System;
using System.Collections.Generic;
using Game.ApplicationRouting;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Bootstrap
{
    /// <summary>
    /// Everything a game template adds to the application shell. It is found in any
    /// <c>GameFeatures</c> folder, so a template branch adds assets and never edits a shell asset. A build loads it
    /// from Addressables by <see cref="Label"/>, which Sync Addressables sets.
    /// Read once while the application is composed; main thread only.
    /// </summary>
    [CreateAssetMenu(fileName = "GameFeatureSet", menuName = "Unity Architect/Application/Game Feature Set")]
    public sealed class GameFeatureSet : ScriptableObject
    {
        /// <summary>The folder a feature set is found in, in Addressables or (older projects) under Resources.</summary>
        public const string Folder = "GameFeatures";

        /// <summary>The Addressables label of the feature sets a build loads at startup.</summary>
        public const string Label = "game-feature-set";

        [Tooltip("Template for a template's feature sets: a game's config of the same type then replaces the " +
                 "template's. Game for a game's own.")]
        [SerializeField]
        private GameFeatureLayer layer;

        [Tooltip("Prefab holding this feature's installers. They install from the prefab asset, so they may " +
                 "only read serialized references.")]
        [SerializeField]
        private GameObject installers;

        [SerializeField]
        private GameScene[] scenes = Array.Empty<GameScene>();

        [SerializeField]
        private ApplicationRoute[] routes = Array.Empty<ApplicationRoute>();

        [SerializeField]
        private ApplicationRouteTransition[] routeOverrides = Array.Empty<ApplicationRouteTransition>();

        [Tooltip("Where the Menu's Play button goes. A game's replaces a template's; one per layer.")]
        [SerializeField]
        private ApplicationRoute playRoute;

        [Header("Replacements")]
        [Tooltip("Replaces the shell's Splash scene. List the scene in Scenes too. A game's replaces a template's; " +
                 "one per layer.")]
        [SerializeField]
        private GameScene splashScene;

        [Tooltip("Replaces the shell's startup Loading scene. List the scene in Scenes too. A game's replaces " +
                 "a template's; one per layer.")]
        [SerializeField]
        private GameScene startupLoadingScene;

        [Tooltip("Replaces the shell's loading scene between routes. List the scene in Scenes too. A game's " +
                 "replaces a template's; one per layer.")]
        [SerializeField]
        private GameScene navigationLoadingScene;

        [Tooltip("Replaces the shell's first route (the Menu), also where a restart returns. List the route in " +
                 "Routes too. A game's replaces a template's; one per layer.")]
        [SerializeField]
        private ApplicationRoute initialRoute;

        [Tooltip("Settings configs (SDK keys, catalogs, defaults) used in place of the shell's config of the same " +
                 "type. Remove one to fall back to the shell's. A game's config replaces a template's of the same type; " +
                 "otherwise only one feature set may supply each type.")]
        [SerializeField]
        private ScriptableObject[] configs = Array.Empty<ScriptableObject>();

        [Header("Additions")]
        [Tooltip("Extra text. Each config must be marked as extending another config.")]
        [SerializeField]
        private LocalizationConfig[] localization = Array.Empty<LocalizationConfig>();

        [Tooltip("Extra action maps, merged with the shell's input actions.")]
        [SerializeField]
        private InputActionAsset[] inputActions = Array.Empty<InputActionAsset>();

        [Tooltip("Popups this feature opens in a scene it does not own, such as a game mode's result popups in the " +
                 "template's Gameplay scene. They join that scene's UI Navigation catalogs.")]
        [SerializeField]
        private ScenePopupCatalogs[] popupCatalogs = Array.Empty<ScenePopupCatalogs>();

        public GameFeatureLayer Layer => layer;

        public GameObject Installers => installers;

        public IReadOnlyList<GameScene> Scenes => scenes;

        public IReadOnlyList<ApplicationRoute> Routes => routes;

        public IReadOnlyList<ApplicationRouteTransition> RouteOverrides => routeOverrides;

        public ApplicationRoute PlayRoute => playRoute;

        public GameScene SplashScene => splashScene;

        public GameScene StartupLoadingScene => startupLoadingScene;

        public GameScene NavigationLoadingScene => navigationLoadingScene;

        public ApplicationRoute InitialRoute => initialRoute;

        public IReadOnlyList<ScriptableObject> Configs => configs;

        public IReadOnlyList<LocalizationConfig> Localization => localization;

        public IReadOnlyList<InputActionAsset> InputActions => inputActions;

        public IReadOnlyList<ScenePopupCatalogs> PopupCatalogs => popupCatalogs ?? Array.Empty<ScenePopupCatalogs>();
    }
}
