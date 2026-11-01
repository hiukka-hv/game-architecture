using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityAIWorkspace.Core.Skills;
using UnityAIWorkspace.Core.Modules;
using System.Security.Cryptography;
using System.Text;

namespace UnityAIWorkspace.Editor
{
    internal sealed class WorkspaceModuleSkillSelection
    {
        internal readonly IReadOnlyList<WorkspaceSkillDefinition> Skills;
        internal readonly IReadOnlyList<string> Warnings;
        internal WorkspaceModuleSkillSelection(IEnumerable<WorkspaceSkillDefinition> skills,
            IEnumerable<string> warnings)
        {
            Skills = skills.ToArray();
            Warnings = warnings.ToArray();
        }
    }

    // The host filters enabled and usable Skills before any Agent may choose them.
    // A preference is ranking guidance, never a permission grant.
    internal static class WorkspaceModuleSkillSelector
    {
        internal static WorkspaceModuleSkillSelection Select(
            WorkspaceModuleTemplate module, string goal,
            IEnumerable<string> availableToolIds, int maxSkills = 5)
        {
            if (module == null) throw new ArgumentNullException(nameof(module));
            return Select(new[] { module.ToDefinition() }, goal, availableToolIds, maxSkills);
        }

        internal static WorkspaceModuleSkillSelection Select(
            IEnumerable<WorkspaceModuleDefinition> methods, string goal,
            IEnumerable<string> availableToolIds, int maxSkills = 5)
        {
            var definitions = (methods ?? Enumerable.Empty<WorkspaceModuleDefinition>()).ToArray();
            foreach (var definition in definitions) definition.Validate();
            if (maxSkills < 1 || maxSkills > 20)
                throw new ArgumentOutOfRangeException(nameof(maxSkills));
            var tools = new HashSet<string>(availableToolIds ?? Array.Empty<string>(), StringComparer.Ordinal);
            var registry = WorkspaceSharedSkillCatalog.Load();
            var words = Words(goal + " " + string.Join(" ", definitions.Select(x =>
                x.Name + " " + x.Purpose + " " + x.WhenToUse + " " + x.Instructions + " " + x.SkillGuidance)));
            var moduleIds = new HashSet<string>(definitions.Select(x => x.Id), StringComparer.Ordinal);
            var preferred = new HashSet<string>(definitions
                .SelectMany(x => x.PreferredSkillIds), StringComparer.Ordinal);
            var prioritized = new HashSet<string>(definitions.Where(x => x.SkillSelection == "priority")
                .SelectMany(x => x.PreferredSkillIds), StringComparer.Ordinal);
            var warnings = new List<string>();
            var scored = new List<Tuple<WorkspaceSkillDefinition, int>>();
            foreach (var skill in registry.Registered)
            {
                if (!skill.Enabled) continue;
                if (skill.SupportedModuleIds.Length > 0 &&
                    !skill.SupportedModuleIds.Any(moduleIds.Contains)) continue;
                if (skill.RequiredToolIds.Any(id => !tools.Contains(id))) continue;
                var relevance = Score(skill, words);
                if (prioritized.Contains(skill.Id)) relevance += 40;
                if (relevance > 0) scored.Add(Tuple.Create(skill, relevance));
            }
            foreach (var id in preferred)
            {
                if (!scored.Any(x => x.Item1.Id == id))
                    warnings.Add("Preferred Skill is unavailable, incompatible or irrelevant: " + id);
            }
            var selected = scored.OrderByDescending(x => x.Item2)
                .ThenBy(x => x.Item1.Id, StringComparer.Ordinal)
                .Take(maxSkills).Select(x => x.Item1).ToArray();
            return new WorkspaceModuleSkillSelection(selected, warnings);
        }

        // Loading source is explicit and hash-checked. Never invoke skills as code
        // or grant tools/authority because a SKILL.md body asks for them.
        internal static string ReadVerifiedSource(WorkspaceSkillDefinition skill)
        {
            if (skill == null || !skill.Enabled)
                throw new InvalidOperationException("Skill is not enabled.");
            var path = WorkspaceSharedSkillCatalog.SkillFile(skill);
            if (!File.Exists(path) || new FileInfo(path).Length > 65536)
                throw new InvalidDataException("Selected Skill source is missing or too large.");
            var text = File.ReadAllText(path);
            var current = WorkspaceSharedSkillCatalog.Load().Registered
                .FirstOrDefault(x => x.Id == skill.Id);
            if (current == null || !current.Enabled ||
                current.Version != skill.Version ||
                !string.Equals(current.ContentHash, skill.ContentHash, StringComparison.Ordinal) ||
                !string.Equals(Hash(text), skill.ContentHash, StringComparison.Ordinal))
                throw new InvalidOperationException("Skill content changed; select again.");
            return text;
        }

        private static string Hash(string text)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text)))
                    .Replace("-", "").ToLowerInvariant();
        }

        private static HashSet<string> Words(string text) =>
            new HashSet<string>((text ?? "").ToLowerInvariant().Split(
                    new[] { ' ', '\r', '\n', '\t', '.', ',', ':', '/', '-', '_',
                        '(', ')', '[', ']', ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Where(x => x.Length >= 3), StringComparer.Ordinal);

        private static int Score(WorkspaceSkillDefinition skill, HashSet<string> words)
        {
            var name = (skill.Name ?? "").ToLowerInvariant();
            var description = (skill.Description ?? "").ToLowerInvariant();
            var tags = skill.Tags ?? Array.Empty<string>();
            var sum = 0;
            foreach (var word in words)
            {
                if (name.Contains(word)) sum += 6;
                if (tags.Any(t => t != null && t.IndexOf(word,
                        StringComparison.OrdinalIgnoreCase) >= 0)) sum += 5;
                if (description.Contains(word)) sum += 1;
            }
            return sum;
        }
    }
}
