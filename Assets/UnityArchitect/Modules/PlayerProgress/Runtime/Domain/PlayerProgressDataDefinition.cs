using System;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Systems.PlayerProgress
{
    /// <summary>Feature-owned schema and pure rules, not a second runtime data owner.</summary>
    public sealed class PlayerProgressDataDefinition<TData> where TData : class
    {
        private readonly Func<TData> _createDefault;
        private readonly Func<TData, string> _validate;
        private readonly Func<PlayerProgressSection, PlayerProgressSection> _migrate;

        public PlayerProgressDataDefinition(
            string id,
            int schemaVersion,
            Func<TData> createDefault,
            Func<TData, string> validate,
            bool isRequired = true,
            Func<PlayerProgressSection, PlayerProgressSection> migrate = null)
        {
            // Reuse the persisted section contract rather than introducing another ID policy.
            PlayerProgressSectionRule rule = new PlayerProgressSectionRule(
                id, schemaVersion, isRequired, section => null);
            Id = rule.Id;
            SchemaVersion = rule.CurrentSchemaVersion;
            IsRequired = rule.IsRequired;
            _createDefault = createDefault ?? throw new ArgumentNullException(nameof(createDefault));
            _validate = validate ?? throw new ArgumentNullException(nameof(validate));
            _migrate = migrate;
        }

        public string Id { get; }
        public int SchemaVersion { get; }
        public bool IsRequired { get; }

        internal PlayerProgressSection CreateDefault(ISaveSerializer serializer)
        {
            return Encode(_createDefault(), serializer);
        }

        internal PlayerProgressSection Encode(TData value, ISaveSerializer serializer)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }
            return new PlayerProgressSection(Id, SchemaVersion, serializer.Serialize(value));
        }

        internal TData Decode(PlayerProgressSection section, ISaveSerializer serializer)
        {
            if (section.Id != Id || section.SchemaVersion != SchemaVersion)
            {
                throw new InvalidOperationException("Prepare the supported section schema before reading it.");
            }
            return serializer.Deserialize<TData>(section.CopyPayload())
                ?? throw new InvalidOperationException("A registered section cannot contain null data.");
        }

        internal PlayerProgressSectionRule CreateRule(ISaveSerializer serializer)
        {
            return new PlayerProgressSectionRule(Id, SchemaVersion, IsRequired,
                section => _validate(Decode(section, serializer)), _migrate);
        }
    }
}
