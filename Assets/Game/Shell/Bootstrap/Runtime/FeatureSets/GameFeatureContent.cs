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
    /// The additions of every feature set, combined in asset-name order so composition does not depend on
    /// how Unity enumerates them. Immutable once built; lives for one composition on the main thread.
    /// </summary>
    internal sealed class GameFeatureContent
    {
        private readonly List<GameFeatureInstaller> _installers = new List<GameFeatureInstaller>();
        private readonly HashSet<GameFeatureInstaller> _gameInstallers = new HashSet<GameFeatureInstaller>();
        private readonly List<GameFeatureLayer> _configLayers = new List<GameFeatureLayer>();
        private readonly List<GameScene> _scenes = new List<GameScene>();
        private readonly List<ApplicationRoute> _routes = new List<ApplicationRoute>();
        private readonly List<ApplicationRouteTransition> _routeOverrides = new List<ApplicationRouteTransition>();
        private readonly List<LocalizationConfig> _localization = new List<LocalizationConfig>();
        private readonly List<InputActionAsset> _inputActions = new List<InputActionAsset>();
        private readonly List<ScriptableObject> _configs = new List<ScriptableObject>();
        private readonly List<(string, ScenePopupCatalogs)> _popupCatalogs = new List<(string, ScenePopupCatalogs)>();
        private readonly LayeredSlot<ApplicationRoute> _playRoute = new LayeredSlot<ApplicationRoute>("play route");
        private readonly LayeredSlot<GameScene> _splashScene = new LayeredSlot<GameScene>("splash scene");
        private readonly LayeredSlot<GameScene> _startupLoadingScene =
            new LayeredSlot<GameScene>("startup loading scene");
        private readonly LayeredSlot<GameScene> _navigationLoadingScene =
            new LayeredSlot<GameScene>("navigation loading scene");
        private readonly LayeredSlot<ApplicationRoute> _initialRoute =
            new LayeredSlot<ApplicationRoute>("initial route");

        private GameFeatureContent()
        {
        }

        public static GameFeatureContent Empty { get; } = new GameFeatureContent();

        public IReadOnlyList<GameFeatureInstaller> Installers => _installers;

        /// <summary>Whether a Game-layer feature set supplied the installer: only those may replace services.</summary>
        public bool IsGameInstaller(GameFeatureInstaller installer) => _gameInstallers.Contains(installer);

        public IReadOnlyList<GameScene> Scenes => _scenes;

        public IReadOnlyList<ApplicationRoute> Routes => _routes;

        public IReadOnlyList<ApplicationRouteTransition> RouteOverrides => _routeOverrides;

        public ApplicationRoute PlayRoute { get; private set; }

        public GameScene SplashScene { get; private set; }

        public GameScene StartupLoadingScene { get; private set; }

        public GameScene NavigationLoadingScene { get; private set; }

        public ApplicationRoute InitialRoute { get; private set; }

        /// <summary>What the feature sets add to and replace in the shell's routing.</summary>
        public ApplicationRoutingExtension RoutingExtension => new ApplicationRoutingExtension(
            _routes, _routeOverrides, PlayRoute, StartupLoadingScene, NavigationLoadingScene, InitialRoute);

        public IReadOnlyList<LocalizationConfig> Localization => _localization;

        public IReadOnlyList<InputActionAsset> InputActions => _inputActions;

        /// <summary>Settings configs the feature sets use in place of the shell's.</summary>
        public GameConfigOverrides ConfigOverrides { get; private set; } = GameConfigOverrides.Empty;

        /// <summary>Popup catalogs the feature sets add to scenes they do not own.</summary>
        public GamePopupCatalogs PopupCatalogs { get; private set; } = GamePopupCatalogs.Empty;

        public static GameFeatureContent Load()
        {
            GameFeatureSet[] featureSets = Resources.LoadAll<GameFeatureSet>(GameFeatureSet.ResourcesFolder);
#if UNITY_EDITOR
            // A player build is checked before it is made (GameFeatureProjectBuildValidator).
            var paths = new List<string>();
            foreach (GameFeatureSet featureSet in featureSets)
            {
                string path = UnityEditor.AssetDatabase.GetAssetPath(featureSet);
                paths.Add(path);
                string mismatch = GameFeatureProjects.FindLayerMismatch(path, featureSet.Layer);
                if (mismatch != null)
                {
                    throw new InvalidOperationException(mismatch);
                }
            }

            string conflict = GameFeatureProjects.FindConflict(paths);
            if (conflict != null)
            {
                throw new InvalidOperationException(conflict);
            }
#endif
            return Combine(featureSets);
        }

        public static GameFeatureContent Combine(IReadOnlyList<GameFeatureSet> featureSets)
        {
            if (featureSets == null)
            {
                throw new ArgumentNullException(nameof(featureSets));
            }

            var ordered = new List<GameFeatureSet>(featureSets);
            if (ordered.Contains(null))
            {
                throw new InvalidOperationException("A game feature set is missing.");
            }

            if (ordered.Exists(featureSet => featureSet.Layer == GameFeatureLayer.Game))
            {
                ordered.RemoveAll(featureSet => featureSet.Layer == GameFeatureLayer.Example);
            }

            ordered.Sort((left, right) => string.CompareOrdinal(left.name, right.name));
            var content = new GameFeatureContent();
            foreach (GameFeatureSet featureSet in ordered)
            {
                content.Add(featureSet);
            }

            List<ScriptableObject> configs = GameConfigOverrides.ApplyLayers(content._configs, content._configLayers);
            GameConfigOverrides.RejectSameType(configs);
            content.ConfigOverrides = new GameConfigOverrides(configs);
            content.PlayRoute = content._playRoute.Resolve();
            content.SplashScene = content._splashScene.Resolve();
            content.StartupLoadingScene = content._startupLoadingScene.Resolve();
            content.NavigationLoadingScene = content._navigationLoadingScene.Resolve();
            content.InitialRoute = content._initialRoute.Resolve();
            content.PopupCatalogs = new GamePopupCatalogs(content._popupCatalogs);
            return content;
        }

        private void Add(GameFeatureSet featureSet)
        {
            AddInstallers(featureSet);
            AddAll(_scenes, featureSet.Scenes, featureSet, "scenes");
            AddAll(_routes, featureSet.Routes, featureSet, "routes");
            AddAll(_routeOverrides, featureSet.RouteOverrides, featureSet, "routeOverrides");
            AddAll(_localization, featureSet.Localization, featureSet, "localization");
            AddAll(_inputActions, featureSet.InputActions, featureSet, "inputActions");
            int firstConfig = _configs.Count;
            AddAll(_configs, featureSet.Configs, featureSet, "configs");
            for (int index = firstConfig; index < _configs.Count; index++)
            {
                _configLayers.Add(featureSet.Layer == GameFeatureLayer.Example
                    ? GameFeatureLayer.Template
                    : featureSet.Layer);
            }
            foreach (ScenePopupCatalogs entry in featureSet.PopupCatalogs)
            {
                _popupCatalogs.Add((featureSet.name, entry));
            }
            _playRoute.Add(featureSet.PlayRoute, featureSet);
            _splashScene.Add(featureSet.SplashScene, featureSet);
            _startupLoadingScene.Add(featureSet.StartupLoadingScene, featureSet);
            _navigationLoadingScene.Add(featureSet.NavigationLoadingScene, featureSet);
            _initialRoute.Add(featureSet.InitialRoute, featureSet);

            foreach (LocalizationConfig config in featureSet.Localization)
            {
                if (!config.IsExtension)
                {
                    throw new InvalidOperationException(
                        $"Feature set '{featureSet.name}' localization '{config.name}' must be marked as " +
                        "extending another config.");
                }
            }
        }

        private void AddInstallers(GameFeatureSet featureSet)
        {
            if (featureSet.Installers == null)
            {
                return;
            }

            GameFeatureInstaller[] found = featureSet.Installers.GetComponentsInChildren<GameFeatureInstaller>(true);
            if (found.Length == 0)
            {
                throw new InvalidOperationException(
                    $"Feature set '{featureSet.name}' installer prefab has no feature installer.");
            }

            _installers.AddRange(found);
            if (featureSet.Layer == GameFeatureLayer.Game)
            {
                _gameInstallers.UnionWith(found);
            }
        }

        /// <summary>
        /// A replacement only one feature set supplies, such as the play route. A game's replaces a template's,
        /// as configs do; two at the same layer are an error.
        /// </summary>
        private sealed class LayeredSlot<T> where T : UnityEngine.Object
        {
            private readonly string _what;
            private readonly List<(T Value, GameFeatureLayer Layer, string Owner)> _supplied =
                new List<(T, GameFeatureLayer, string)>();

            public LayeredSlot(string what)
            {
                _what = what;
            }

            public void Add(T supplied, GameFeatureSet featureSet)
            {
                if (supplied != null)
                {
                    GameFeatureLayer layer = featureSet.Layer == GameFeatureLayer.Example
                        ? GameFeatureLayer.Template
                        : featureSet.Layer;
                    _supplied.Add((supplied, layer, featureSet.name));
                }
            }

            public T Resolve()
            {
                bool hasGame = _supplied.Exists(entry => entry.Layer == GameFeatureLayer.Game);
                GameFeatureLayer layer = hasGame ? GameFeatureLayer.Game : GameFeatureLayer.Template;
                List<(T Value, GameFeatureLayer Layer, string Owner)> winners =
                    _supplied.FindAll(entry => entry.Layer == layer);
                if (winners.Count > 1)
                {
                    throw new InvalidOperationException(
                        $"Feature sets '{winners[0].Owner}' and '{winners[1].Owner}' both supply the {_what} as " +
                        $"{layer}; only one may.");
                }

                return winners.Count == 1 ? winners[0].Value : null;
            }
        }

        private static void AddAll<T>(
            List<T> target, IReadOnlyList<T> additions, GameFeatureSet owner, string fieldName)
            where T : class
        {
            for (int index = 0; index < additions.Count; index++)
            {
                T addition = additions[index];
                if (addition == null || addition is UnityEngine.Object asset && asset == null)
                {
                    throw new InvalidOperationException(
                        $"Feature set '{owner.name}' field '{fieldName}' has an empty entry at index {index}.");
                }

                target.Add(addition);
            }
        }
    }
}
