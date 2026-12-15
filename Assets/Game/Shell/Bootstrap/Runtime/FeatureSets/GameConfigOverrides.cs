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

        internal GameConfigOverrides(IReadOnlyList<ScriptableObject> configs)
        {
            _configs = new List<ScriptableObject>(configs ?? throw new ArgumentNullException(nameof(configs)));
        }

        public static GameConfigOverrides Empty { get; } = new GameConfigOverrides(Array.Empty<ScriptableObject>());

        public IReadOnlyList<ScriptableObject> Configs => _configs;

        /// <summary>The overrides registered in <paramref name="provider"/>, or none.</summary>
        public static GameConfigOverrides From(IServiceProvider provider)
        {
            return provider?.GetService(typeof(GameConfigOverrides)) as GameConfigOverrides ?? Empty;
        }

        /// <summary>The supplied config that fits <typeparamref name="T"/>, or <paramref name="own"/>.</summary>
        public T Resolve<T>(T own)
            where T : ScriptableObject
        {
            for (int index = 0; index < _configs.Count; index++)
            {
                if (_configs[index] is T supplied)
                {
                    return supplied;
                }
            }

            return own;
        }

        /// <summary>
        /// Drops each template config that a game config of the same type replaces, and puts the game's configs
        /// first, so <see cref="Resolve{T}"/> picks the game's one when a template supplies a sibling type (a game's
        /// composite analytics provider over the template's Firebase provider). <paramref name="layers"/> holds the
        /// layer of the feature set that supplied each config.
        /// </summary>
        internal static List<ScriptableObject> ApplyLayers(
            IReadOnlyList<ScriptableObject> configs, IReadOnlyList<GameFeatureLayer> layers)
        {
            var game = new List<ScriptableObject>(configs.Count);
            var others = new List<ScriptableObject>(configs.Count);
            for (int index = 0; index < configs.Count; index++)
            {
                if (layers[index] == GameFeatureLayer.Game)
                {
                    game.Add(configs[index]);
                }
                else if (layers[index] != GameFeatureLayer.Template || !ReplacedByGame(configs, layers, configs[index]))
                {
                    others.Add(configs[index]);
                }
            }

            game.AddRange(others);
            return game;
        }

        private static bool ReplacedByGame(
            IReadOnlyList<ScriptableObject> configs, IReadOnlyList<GameFeatureLayer> layers, ScriptableObject config)
        {
            Type type = config.GetType();
            for (int index = 0; index < configs.Count; index++)
            {
                Type other = configs[index].GetType();
                bool sameType = type.IsAssignableFrom(other) || other.IsAssignableFrom(type);
                if (layers[index] == GameFeatureLayer.Game && sameType)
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
