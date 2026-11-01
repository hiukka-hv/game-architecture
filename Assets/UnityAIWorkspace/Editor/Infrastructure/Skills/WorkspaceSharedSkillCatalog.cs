using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityAIWorkspace.Core.Skills;

namespace UnityAIWorkspace.Editor
{
    internal static class WorkspaceSharedSkillCatalog
    {
        internal static string BundledRoot => WorkspaceStoragePaths.BundledSkillsRoot;

        internal static string SkillFile(WorkspaceSkillDefinition skill)
        {
            if (skill == null) throw new ArgumentNullException(nameof(skill));
            if (skill.Id.StartsWith("installed:", StringComparison.Ordinal))
            {
                var id = skill.Id.Substring("installed:".Length);
                var item = WorkspaceInstalledSkills.Installed.FirstOrDefault(x => x.id == id);
                if (item == null) throw new InvalidDataException("Installed Skill is absent.");
                return WorkspaceInstalledSkills.FilePath(item);
            }
            if (skill.Id.StartsWith("bundled:", StringComparison.Ordinal))
            {
                var folder = skill.Id.Substring("bundled:".Length);
                if (folder.Length == 0 || folder.Any(c => !(char.IsLower(c) || char.IsDigit(c) || c == '-')))
                    throw new InvalidDataException("Invalid bundled Skill ID.");
                return Path.Combine(BundledRoot, folder, "SKILL.md");
            }
            throw new InvalidDataException("Unknown Skill source.");
        }

        internal static WorkspaceSharedSkillRegistry Load()
        {
            var definitions = new List<WorkspaceSkillDefinition>();
            foreach (var item in WorkspaceInstalledSkills.Installed)
                Add(definitions, "installed:" + item.id, item.name, item.version,
                    item.description, WorkspaceInstalledSkills.FilePath(item), item.enabled);
            if (Directory.Exists(BundledRoot))
                foreach (var folder in Directory.GetDirectories(BundledRoot)
                    .OrderBy(x => x, StringComparer.Ordinal).Take(64))
                {
                    var name = Path.GetFileName(folder);
                    if (string.IsNullOrWhiteSpace(name) ||
                        name.Any(c => !(char.IsLower(c) || char.IsDigit(c) || c == '-'))) continue;
                    var file = Path.Combine(folder, "SKILL.md");
                    if (!File.Exists(file)) continue;
                    Add(definitions, "bundled:" + name, name, "bundled", null, file, true);
                }
            return new WorkspaceSharedSkillRegistry(definitions);
        }

        private static void Add(List<WorkspaceSkillDefinition> definitions, string id,
            string name, string version, string description, string file, bool enabled)
        {
            if (!File.Exists(file) || new FileInfo(file).Length > 65536)
                throw new InvalidDataException("Skill source is missing or exceeds the metadata budget.");
            var markdown = File.ReadAllText(file);
            var sourceName = FlatScalar(markdown, "name");
            var sourceVersion = FlatScalar(markdown, "version");
            var sourceDescription = FlatScalar(markdown, "description");
            name = string.IsNullOrWhiteSpace(sourceName) ? name : sourceName;
            version = string.IsNullOrWhiteSpace(sourceVersion) ? version : sourceVersion;
            description = string.IsNullOrWhiteSpace(sourceDescription) ? description ?? "" : sourceDescription;
            if (name.Length > 160 || version.Length > 256 || description.Length > 2048)
                throw new InvalidDataException("Skill metadata exceeds its field budget.");
            definitions.Add(new WorkspaceSkillDefinition(id, name, version,
                description, FlatMetadata(markdown, "tags"),
                FlatMetadata(markdown, "required-tools"), FlatMetadata(markdown, "supported-modules"),
                HashText(markdown), enabled));
        }

        // Optional flat frontmatter fields only. No YAML executable content, no
        // parsing freeform body as commands. Unknown fields remain inert.
        private static string FlatScalar(string markdown, string field)
        {
            if (string.IsNullOrEmpty(markdown) ||
                !markdown.StartsWith("---", StringComparison.Ordinal))
                return "";
            var end = markdown.IndexOf("\n---", 3, StringComparison.Ordinal);
            if (end < 0 || end > 8192) return "";
            var prefix = field + ":";
            var line = markdown.Substring(0, end).Split('\n')
                .FirstOrDefault(x =>
                    x.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
            return line == null ? "" :
                line.Trim().Substring(prefix.Length).Trim().Trim('"', '\'');
        }

        private static string[] FlatMetadata(string markdown, string field)
        {
            if (!markdown.StartsWith("---", StringComparison.Ordinal))
                return Array.Empty<string>();
            var end = markdown.IndexOf("\n---", 3, StringComparison.Ordinal);
            if (end < 0 || end > 8192) return Array.Empty<string>();
            var lines = markdown.Substring(0, end).Split('\n');
            var prefix = field + ":";
            var line = lines.FirstOrDefault(x =>
                x.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
            if (line == null) return Array.Empty<string>();
            var value = line.Trim().Substring(prefix.Length).Trim()
                .TrimStart('[').TrimEnd(']');
            return value.Split(',').Select(x => x.Trim().Trim('"', '\''))
                .Where(x => x.Length > 0 && x.Length <= 80)
                .Take(32).ToArray();
        }

        private static string HashText(string text)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(
                    Encoding.UTF8.GetBytes(text))).Replace("-", "").ToLowerInvariant();
        }
    }
}
