using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.PlayerProgress
{
    /// <summary>A detached, single-submission edit. Changing a read value requires an explicit Set.</summary>
    public sealed class PlayerProgressDraft
    {
        private readonly object _gate = new object();
        private readonly PlayerProgressRegistry _registry;
        private readonly PlayerProgressSnapshot _baseline;
        private readonly Dictionary<string, PlayerProgressSection> _changes =
            new Dictionary<string, PlayerProgressSection>(StringComparer.Ordinal);
        private PlayerProgressSnapshot _replacement;
        private bool _isSubmitted;

        internal PlayerProgressDraft(object sessionIdentity, long revision,
            PlayerProgressSnapshot baseline, PlayerProgressRegistry registry)
        {
            SessionIdentity = sessionIdentity;
            Revision = revision;
            _baseline = baseline;
            _registry = registry;
        }

        public long Revision { get; }
        internal object SessionIdentity { get; }

        public TData Read<TData>(PlayerProgressDataDefinition<TData> definition) where TData : class
        {
            PlayerProgressSnapshot snapshot;
            lock (_gate)
            {
                snapshot = Capture();
            }
            return _registry.Read(snapshot, definition);
        }

        public void Set<TData>(PlayerProgressDataDefinition<TData> definition, TData value) where TData : class
        {
            PlayerProgressSection section = _registry.Encode(definition, value);
            lock (_gate)
            {
                if (_isSubmitted)
                {
                    throw new InvalidOperationException("This draft was submitted; begin a new edit.");
                }
                _changes[section.Id] = section;
            }
        }

        /// <summary>
        /// Stages a complete replacement without changing this draft's original session or revision.
        /// Capture the draft before loading external data; a concurrent edit then makes commit stale.
        /// The supplied section set is authoritative, including opaque sections; no local data is merged.
        /// Clears earlier Set calls. Validation and migration still run at commit, before publication.
        /// Callers own source authorization and the safe route boundary, and must persist before publishing restores.
        /// </summary>
        public void ReplaceWith(PlayerProgressSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }
            lock (_gate)
            {
                if (_isSubmitted)
                {
                    throw new InvalidOperationException("This draft was submitted; begin a new edit.");
                }
                _replacement = snapshot;
                _changes.Clear();
            }
        }

        internal PlayerProgressSnapshot Submit()
        {
            lock (_gate)
            {
                if (_isSubmitted)
                {
                    throw new InvalidOperationException("A progress draft can be submitted only once.");
                }
                PlayerProgressSnapshot snapshot = Capture();
                _isSubmitted = true;
                return snapshot;
            }
        }

        private PlayerProgressSnapshot Capture()
        {
            PlayerProgressSnapshot baseline = _replacement ?? _baseline;
            if (_changes.Count == 0)
            {
                return baseline;
            }
            Dictionary<string, PlayerProgressSection> sections =
                new Dictionary<string, PlayerProgressSection>(StringComparer.Ordinal);
            foreach (PlayerProgressSection section in baseline.Sections)
            {
                sections.Add(section.Id, section);
            }
            foreach (PlayerProgressSection section in _changes.Values)
            {
                sections[section.Id] = section;
            }
            return new PlayerProgressSnapshot(Guid.NewGuid().ToString("N"), sections.Values);
        }
    }
}
