using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Scene
{
    public sealed class SceneRegistry
    {
        private readonly Dictionary<string, SceneDefinition> _definitions;
        private bool _sealed;

        public SceneRegistry()
        {
            _definitions =
                new Dictionary<string, SceneDefinition>(
                    StringComparer.Ordinal);
        }

        public SceneRegistry Add(
            SceneDefinition definition)
        {
            if (_sealed)
            {
                throw new InvalidOperationException(
                    "Scene registry has already been sealed.");
            }

            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            if (_definitions.ContainsKey(definition.Id))
            {
                throw new InvalidOperationException(
                    $"Scene '{definition.Id}' is already registered.");
            }

            _definitions.Add(
                definition.Id,
                definition);

            return this;
        }

        public bool Contains(
            string sceneId)
        {
            if (string.IsNullOrWhiteSpace(sceneId))
            {
                return false;
            }

            return _definitions.ContainsKey(sceneId);
        }

        public SceneDefinition Get(
            string sceneId)
        {
            if (string.IsNullOrWhiteSpace(sceneId))
            {
                throw new ArgumentException(
                    "Scene id cannot be null or whitespace.",
                    nameof(sceneId));
            }

            if (!_definitions.TryGetValue(
                    sceneId,
                    out SceneDefinition definition))
            {
                throw new InvalidOperationException(
                    $"Scene '{sceneId}' is not registered.");
            }

            return definition;
        }

        internal void Seal()
        {
            _sealed = true;
        }
    }
}
