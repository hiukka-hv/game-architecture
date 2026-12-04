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
        private readonly List<GameScene> _scenes = new List<GameScene>();
        private readonly List<ApplicationRoute> _routes = new List<ApplicationRoute>();
        private readonly List<ApplicationRouteTransition> _routeOverrides = new List<ApplicationRouteTransition>();
        private readonly List<LocalizationConfig> _localization = new List<LocalizationConfig>();
        private readonly List<InputActionAsset> _inputActions = new List<InputActionAsset>();

        private GameFeatureContent()
        {
        }

        public static GameFeatureContent Empty { get; } = new GameFeatureContent();

        public IReadOnlyList<GameFeatureInstaller> Installers => _installers;

        public IReadOnlyList<GameScene> Scenes => _scenes;

        public IReadOnlyList<ApplicationRoute> Routes => _routes;

        public IReadOnlyList<ApplicationRouteTransition> RouteOverrides => _routeOverrides;

        public ApplicationRoute PlayRoute { get; private set; }

        public IReadOnlyList<LocalizationConfig> Localization => _localization;

        public IReadOnlyList<InputActionAsset> InputActions => _inputActions;

        public static GameFeatureContent Load()
        {
            return Combine(Resources.LoadAll<GameFeatureSet>(GameFeatureSet.ResourcesFolder));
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

            ordered.Sort((left, right) => string.CompareOrdinal(left.name, right.name));
            var content = new GameFeatureContent();
            foreach (GameFeatureSet featureSet in ordered)
            {
                content.Add(featureSet);
            }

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
            AddPlayRoute(featureSet);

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
        }

        private void AddPlayRoute(GameFeatureSet featureSet)
        {
            if (featureSet.PlayRoute == null)
            {
                return;
            }

            if (PlayRoute != null)
            {
                throw new InvalidOperationException(
                    $"Feature set '{featureSet.name}' supplies a second play route; only one is allowed.");
            }

            PlayRoute = featureSet.PlayRoute;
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
