using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace UnityArchitect.Systems.Scene
{
    public sealed class SceneRegistry
    {
        private readonly Dictionary<string, SceneDefinition> _definitions;
        private readonly HashSet<string> _assets;
        private readonly List<SceneDefinition> _orderedDefinitions;
        private readonly ReadOnlyCollection<SceneDefinition>
            _readOnlyDefinitions;
        private bool _sealed;

        public int Count => _orderedDefinitions.Count;

        public IReadOnlyList<SceneDefinition> Definitions =>
            _readOnlyDefinitions;

        public SceneRegistry()
        {
            _definitions =
                new Dictionary<string, SceneDefinition>(
                    StringComparer.Ordinal);
            _assets = new HashSet<string>(StringComparer.Ordinal);
            _orderedDefinitions = new List<SceneDefinition>();
            _readOnlyDefinitions = _orderedDefinitions.AsReadOnly();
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

            if (!_assets.Add(definition.Asset))
            {
                throw new InvalidOperationException(
                    $"Scene asset '{definition.Asset}' is already registered.");
            }

            _definitions.Add(
                definition.Id,
                definition);
            _orderedDefinitions.Add(definition);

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

        public bool TryGet(
            string sceneId,
            out SceneDefinition definition)
        {
            if (string.IsNullOrWhiteSpace(sceneId))
            {
                definition = null;
                return false;
            }

            return _definitions.TryGetValue(sceneId, out definition);
        }

        internal void Seal()
        {
            _sealed = true;
        }
    }
}
