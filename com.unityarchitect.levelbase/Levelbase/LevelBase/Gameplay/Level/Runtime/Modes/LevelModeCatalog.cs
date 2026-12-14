using System;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// The modes this game offers, and which one opens by default. An empty catalog, or none at all, still runs
    /// the level with <see cref="DefaultLevelMode"/>. Edit it in the Inspector.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Gameplay/Level Mode Catalog", fileName = "LevelModeCatalog")]
    public sealed class LevelModeCatalog : ScriptableObject
    {
        public const string FallbackModeId = "campaign";

        [SerializeField] private LevelModeDefinition[] modes = Array.Empty<LevelModeDefinition>();
        [SerializeField] private LevelModeDefinition defaultMode;

        public System.Collections.Generic.IReadOnlyList<LevelModeDefinition> Modes => modes;

        /// <summary>The mode with this id, the default mode for an empty id, or a rule-free fallback.</summary>
        public static LevelModeDefinition Resolve(LevelModeCatalog catalog, string modeId = null)
        {
            if (catalog != null)
            {
                if (string.IsNullOrWhiteSpace(modeId))
                {
                    return catalog.Default() ?? LevelModeDefinition.CreateDefault(FallbackModeId);
                }

                foreach (LevelModeDefinition definition in catalog.modes)
                {
                    if (definition != null && definition.ModeId == modeId)
                    {
                        return definition;
                    }
                }

                throw new ArgumentException($"Level mode catalog '{catalog.name}' has no mode '{modeId}'.",
                    nameof(modeId));
            }

            return LevelModeDefinition.CreateDefault(string.IsNullOrWhiteSpace(modeId) ? FallbackModeId : modeId);
        }

        private LevelModeDefinition Default()
        {
            if (defaultMode != null)
            {
                return defaultMode;
            }

            foreach (LevelModeDefinition definition in modes)
            {
                if (definition != null)
                {
                    return definition;
                }
            }

            return null;
        }
    }
}
