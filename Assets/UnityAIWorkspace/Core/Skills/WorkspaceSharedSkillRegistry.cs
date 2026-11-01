using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityAIWorkspace.Core.Skills
{
    // A skill supplies instructions, not permission to execute tools.
    // All metadata is independent of Unity, Codex and module implementation.
    public sealed class WorkspaceSkillDefinition
    {
        public string Id { get; }
        public string Name { get; }
        public string Version { get; }
        public string Description { get; }
        public string[] Tags { get; }
        public string[] RequiredToolIds { get; }
        public string[] SupportedModuleIds { get; }
        public string ContentHash { get; }
        public bool Enabled { get; }

        public WorkspaceSkillDefinition(string id, string name, string version,
            string description, IEnumerable<string> tags,
            IEnumerable<string> requiredToolIds, IEnumerable<string> supportedModuleIds,
            string contentHash, bool enabled)
        {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name) ||
                string.IsNullOrWhiteSpace(contentHash))
                throw new ArgumentException("A skill requires an ID, name and content hash.");
            Id = id.Trim();
            Name = name.Trim();
            Version = version ?? "";
            Description = description ?? "";
            Tags = Normalize(tags);
            RequiredToolIds = Normalize(requiredToolIds);
            SupportedModuleIds = Normalize(supportedModuleIds);
            ContentHash = contentHash;
            Enabled = enabled;
        }

        private static string[] Normalize(IEnumerable<string> values) =>
            (values ?? Enumerable.Empty<string>())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public sealed class WorkspaceSharedSkillRegistry
    {
        private readonly Dictionary<string, WorkspaceSkillDefinition> skills =
            new Dictionary<string, WorkspaceSkillDefinition>(StringComparer.Ordinal);
        public WorkspaceSharedSkillRegistry(IEnumerable<WorkspaceSkillDefinition> definitions)
        {
            if (definitions == null) throw new ArgumentNullException(nameof(definitions));
            foreach (var skill in definitions)
            {
                if (skill == null || skills.ContainsKey(skill.Id))
                    throw new ArgumentException("Duplicate or invalid skill.");
                skills.Add(skill.Id, skill);
            }
        }

        public IReadOnlyList<WorkspaceSkillDefinition> Registered =>
            skills.Values.OrderBy(x => x.Name, StringComparer.Ordinal).ToArray();

        // Compatibility and availability filter only; Skill selection never grants Tools.
        public IReadOnlyList<WorkspaceSkillDefinition> Resolve(string moduleId,
            IEnumerable<string> availableToolIds)
        {
            var tools = new HashSet<string>(
                availableToolIds ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
            var result = new List<WorkspaceSkillDefinition>();
            foreach (var skill in skills.Values)
            {
                if (!skill.Enabled) continue;
                if (skill.SupportedModuleIds.Length > 0 &&
                    !skill.SupportedModuleIds.Contains(moduleId, StringComparer.Ordinal))
                    continue;
                if (skill.RequiredToolIds.Any(x => !tools.Contains(x))) continue;
                result.Add(skill);
            }
            return result.OrderBy(x => x.Id, StringComparer.Ordinal).ToArray();
        }
    }
}
