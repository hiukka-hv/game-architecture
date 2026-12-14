using System;

namespace UnityArchitect.Systems.PlayerProgress
{
    /// <summary>Game-owned pure validation and migration for one section; never mutate runtime owners here.</summary>
    public sealed class PlayerProgressSectionRule
    {
        public PlayerProgressSectionRule(
            string id,
            int currentSchemaVersion,
            bool isRequired,
            Func<PlayerProgressSection, string> validate,
            Func<PlayerProgressSection, PlayerProgressSection> migrate = null)
        {
            if (string.IsNullOrWhiteSpace(id) || id.Length > 128 ||
                !string.Equals(id, id.Trim(), StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    "Section ID must be nonblank, unpadded and at most 128 characters.", nameof(id));
            }
            if (currentSchemaVersion < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(currentSchemaVersion));
            }
            Id = id;
            CurrentSchemaVersion = currentSchemaVersion;
            IsRequired = isRequired;
            Validate = validate ?? throw new ArgumentNullException(nameof(validate));
            Migrate = migrate;
        }

        public string Id { get; }
        public int CurrentSchemaVersion { get; }
        public bool IsRequired { get; }

        internal Func<PlayerProgressSection, string> Validate { get; }
        internal Func<PlayerProgressSection, PlayerProgressSection> Migrate { get; }
    }
}
