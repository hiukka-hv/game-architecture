using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Bootstrap
{
    /// <summary>
    /// The settings configs a game's feature set supplies in place of the shell's: SDK keys, catalogs, defaults.
    /// An installer asks for the config it holds and gets the game's one of that type, or keeps its own when the
    /// game supplies none. Immutable once built; registered once per composition.
    /// </summary>
    public sealed class GameConfigOverrides
    {
        private readonly List<ScriptableObject> _configs;
        private readonly List<GameFeatureLayer> _layers;

        /// <param name="layers">The layer of each config; null treats them all as one layer.</param>
        internal GameConfigOverrides(IReadOnlyList<ScriptableObject> configs,
            IReadOnlyList<GameFeatureLayer> layers = null)
        {
            _configs = new List<ScriptableObject>(configs ?? throw new ArgumentNullException(nameof(configs)));
            _layers = layers != null && layers.Count == _configs.Count ? new List<GameFeatureLayer>(layers) : null;
        }

        public static GameConfigOverrides Empty { get; } = new GameConfigOverrides(Array.Empty<ScriptableObject>());

        public IReadOnlyList<ScriptableObject> Configs => _configs;

        /// <summary>The overrides registered in <paramref name="provider"/>, or none.</summary>
        public static GameConfigOverrides From(IServiceProvider provider)
        {
            return provider?.GetService(typeof(GameConfigOverrides)) as GameConfigOverrides ?? Empty;
        }

        /// <summary>
        /// The supplied config that fits <typeparamref name="T"/>, or <paramref name="own"/>. Throws when two configs
        /// of the strongest layer that supplies one both fit it, such as a Firebase provider and a composite
        /// provider in the same game feature set, so the one used is never decided by list order.
        /// </summary>
        public T Resolve<T>(T own)
            where T : ScriptableObject
        {
            int found = -1;
            for (int index = 0; index < _configs.Count; index++)
            {
                if (!(_configs[index] is T))
                {
                    continue;
                }

                if (found < 0)
                {
                    found = index;
                }
                else if (LayerOf(index) == LayerOf(found))
                {
                    throw new InvalidOperationException(
                        $"Feature sets supply two configs for {typeof(T).Name} in the {LayerOf(found)} layer " +
                        $"('{_configs[found].name}', '{_configs[index].name}'); only one is allowed.");
                }
            }

            return found < 0 ? own : (T)_configs[found];
        }

        private GameFeatureLayer LayerOf(int index) => _layers != null ? _layers[index] : GameFeatureLayer.Game;

        /// <summary>
        /// Drops each config that a config of the same type from a stronger layer replaces (Game over Example over
        /// Template), and orders the rest Game, Example, Template, so <see cref="Resolve{T}"/> picks the strongest one
        /// when a weaker layer supplies a sibling type (a game's composite analytics provider over the template's
        /// Firebase provider). An example runs on the template the way a game does, and is dropped when a game
        /// exists. <paramref name="layers"/> holds the layer of the feature set that supplied each config.
        /// </summary>
        internal static List<ScriptableObject> ApplyLayers(
            IReadOnlyList<ScriptableObject> configs, IReadOnlyList<GameFeatureLayer> layers)
        {
            return ApplyLayers(configs, layers, out _);
        }

        /// <param name="resultLayers">The layer of each kept config, in the same order.</param>
        internal static List<ScriptableObject> ApplyLayers(IReadOnlyList<ScriptableObject> configs,
            IReadOnlyList<GameFeatureLayer> layers, out List<GameFeatureLayer> resultLayers)
        {
            var result = new List<ScriptableObject>(configs.Count);
            resultLayers = new List<GameFeatureLayer>(configs.Count);
            foreach (GameFeatureLayer layer in new[] { GameFeatureLayer.Game, GameFeatureLayer.Example, GameFeatureLayer.Template })
            {
                for (int index = 0; index < configs.Count; index++)
                {
                    if (layers[index] == layer && !ReplacedByStronger(configs, layers, index))
                    {
                        result.Add(configs[index]);
                        resultLayers.Add(layer);
                    }
                }
            }

            return result;
        }

        private static int Strength(GameFeatureLayer layer) =>
            layer == GameFeatureLayer.Game ? 2 : layer == GameFeatureLayer.Example ? 1 : 0;

        private static bool ReplacedByStronger(
            IReadOnlyList<ScriptableObject> configs, IReadOnlyList<GameFeatureLayer> layers, int configIndex)
        {
            Type type = configs[configIndex].GetType();
            int strength = Strength(layers[configIndex]);
            for (int index = 0; index < configs.Count; index++)
            {
                Type other = configs[index].GetType();
                bool sameType = type.IsAssignableFrom(other) || other.IsAssignableFrom(type);
                if (sameType && Strength(layers[index]) > strength)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Throws when two supplied configs fit the same type, so which one wins is never a guess.</summary>
        internal static void RejectSameType(IReadOnlyList<ScriptableObject> configs)
        {
            for (int index = 0; index < configs.Count; index++)
            {
                for (int other = index + 1; other < configs.Count; other++)
                {
                    Type first = configs[index].GetType();
                    Type second = configs[other].GetType();
                    if (first.IsAssignableFrom(second) || second.IsAssignableFrom(first))
                    {
                        throw new InvalidOperationException(
                            $"Feature sets supply two configs of type '{first.Name}' ('{configs[index].name}', " +
                            $"'{configs[other].name}'); only one is allowed.");
                    }
                }
            }
        }
    }
}
