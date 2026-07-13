using System;

namespace UnityArchitect.Systems.Scene
{
    public sealed class SceneDefinition
    {
        public string Id { get; }

        public string Asset { get; }

        public bool Persistent { get; }

        public SceneDefinition(
            string id,
            string asset,
            bool persistent = false)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException(
                    "Scene id cannot be null or whitespace.",
                    nameof(id));
            }

            if (string.IsNullOrWhiteSpace(asset))
            {
                throw new ArgumentException(
                    "Scene asset cannot be null or whitespace.",
                    nameof(asset));
            }

            Id = id;
            Asset = asset;
            Persistent = persistent;
        }
    }
}