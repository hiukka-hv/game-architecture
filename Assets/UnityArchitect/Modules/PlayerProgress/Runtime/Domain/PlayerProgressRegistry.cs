using System;
using System.Collections.Generic;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Systems.PlayerProgress
{
    /// <summary>Compose once, then seal. The supplied serializer and pure callbacks must be thread-safe.</summary>
    public sealed class PlayerProgressRegistry
    {
        private readonly ISaveSerializer _serializer;
        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
        private readonly List<PlayerProgressSectionRule> _rules = new List<PlayerProgressSectionRule>();
        private readonly Func<PlayerProgressSnapshot, string> _validateSnapshot;
        private PlayerProgressSnapshotPreparer _preparer;

        public PlayerProgressRegistry(
            ISaveSerializer serializer,
            int maximumPayloadBytes,
            Func<PlayerProgressSnapshot, string> validateSnapshot)
        {
            _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
            _validateSnapshot = validateSnapshot ?? throw new ArgumentNullException(nameof(validateSnapshot));
            if (maximumPayloadBytes <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumPayloadBytes));
            }
            MaximumPayloadBytes = maximumPayloadBytes;
            Sections = _rules.AsReadOnly();
        }

        public int MaximumPayloadBytes { get; }
        public bool IsSealed => _preparer != null;
        public IReadOnlyList<PlayerProgressSectionRule> Sections { get; }

        public void Register<TData>(PlayerProgressDataDefinition<TData> definition) where TData : class
        {
            if (IsSealed)
            {
                throw new InvalidOperationException("Progress registration is sealed for this composition.");
            }
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }
            if (_entries.Count == 128 || _entries.ContainsKey(definition.Id))
            {
                throw new ArgumentException("Progress definitions require unique IDs, up to 128.", nameof(definition));
            }
            _entries.Add(definition.Id, new Entry(definition, () => definition.CreateDefault(_serializer)));
            _rules.Add(definition.CreateRule(_serializer));
        }

        public void Seal()
        {
            if (IsSealed)
            {
                return;
            }
            if (_entries.Count == 0)
            {
                throw new InvalidOperationException(
                    "Register at least one progress section before opening a profile.");
            }
            _preparer = new PlayerProgressSnapshotPreparer(_rules, MaximumPayloadBytes, _validateSnapshot);
        }

        /// <summary>
        /// Decodes only this section into a detached value. Cache derived views by session and revision.
        /// </summary>
        public TData Read<TData>(PlayerProgressSnapshot snapshot, PlayerProgressDataDefinition<TData> definition)
            where TData : class
        {
            RequireDefinition(definition);
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }
            foreach (PlayerProgressSection section in snapshot.Sections)
            {
                if (section.Id == definition.Id)
                {
                    return definition.Decode(section, _serializer);
                }
            }
            throw new KeyNotFoundException("The requested progress section is absent; defaults were not applied.");
        }

        internal PlayerProgressSection Encode<TData>(PlayerProgressDataDefinition<TData> definition, TData value)
            where TData : class
        {
            RequireDefinition(definition);
            PlayerProgressSection section = definition.Encode(value, _serializer);
            if (section.PayloadSize > MaximumPayloadBytes)
            {
                throw new ArgumentException("Section exceeds the profile payload limit.", nameof(value));
            }
            return section;
        }

        internal PlayerProgressPreparationResult Prepare(PlayerProgressSnapshot snapshot,
            System.Threading.CancellationToken cancellationToken)
        {
            if (!IsSealed)
            {
                throw new InvalidOperationException("Seal registration before preparing progress.");
            }
            return _preparer.Prepare(snapshot, cancellationToken);
        }

        internal PlayerProgressSnapshot CreateDefaults()
        {
            List<PlayerProgressSection> sections = new List<PlayerProgressSection>(_entries.Count);
            long bytes = 0;
            foreach (Entry entry in _entries.Values)
            {
                PlayerProgressSection section = entry.CreateDefault();
                bytes += section.PayloadSize;
                if (bytes > MaximumPayloadBytes)
                {
                    throw new InvalidOperationException("Default progress exceeds the profile payload limit.");
                }
                sections.Add(section);
            }
            return new PlayerProgressSnapshot(Guid.NewGuid().ToString("N"), sections);
        }

        private void RequireDefinition<TData>(PlayerProgressDataDefinition<TData> definition) where TData : class
        {
            if (definition == null || !_entries.TryGetValue(definition.Id, out Entry entry) ||
                !ReferenceEquals(entry.Definition, definition))
            {
                throw new ArgumentException("Use the exact definition registered in this composition.",
                    nameof(definition));
            }
        }

        private sealed class Entry
        {
            internal Entry(object definition, Func<PlayerProgressSection> createDefault)
            {
                Definition = definition;
                CreateDefault = createDefault;
            }

            internal object Definition { get; }
            internal Func<PlayerProgressSection> CreateDefault { get; }
        }
    }
}
