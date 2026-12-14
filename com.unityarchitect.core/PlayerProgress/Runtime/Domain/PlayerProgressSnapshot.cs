using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace UnityArchitect.Systems.PlayerProgress
{
    public sealed class PlayerProgressSnapshot
    {
        private readonly ReadOnlyCollection<PlayerProgressSection> _sections;

        public PlayerProgressSnapshot(string id, IEnumerable<PlayerProgressSection> sections)
        {
            if (!Guid.TryParseExact(id, "N", out Guid parsed) || parsed == Guid.Empty)
            {
                throw new ArgumentException("Snapshot ID must be a nonempty GUID in N format.", nameof(id));
            }
            if (sections == null)
            {
                throw new ArgumentNullException(nameof(sections));
            }
            List<PlayerProgressSection> captured = new List<PlayerProgressSection>();
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (PlayerProgressSection section in sections)
            {
                if (section == null || !ids.Add(section.Id) || captured.Count == 128)
                {
                    throw new ArgumentException(
                        "Sections must be unique, nonnull and limited to 128.", nameof(sections));
                }
                captured.Add(section);
            }
            if (captured.Count == 0)
            {
                throw new ArgumentException("A snapshot must contain at least one section.", nameof(sections));
            }
            captured.Sort((left, right) => string.CompareOrdinal(left.Id, right.Id));
            _sections = captured.AsReadOnly();
            Id = parsed.ToString("N");
        }

        public string Id { get; }
        public IReadOnlyList<PlayerProgressSection> Sections => _sections;

        internal bool ContentEquals(PlayerProgressSnapshot other)
        {
            if (_sections.Count != other._sections.Count)
            {
                return false;
            }
            for (int index = 0; index < _sections.Count; index++)
            {
                if (!_sections[index].ContentEquals(other._sections[index]))
                {
                    return false;
                }
            }
            return true;
        }
    }
}
