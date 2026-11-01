using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityAIWorkspace.Core.Skills;

namespace UnityAIWorkspace.Editor
{
    // Read Skill reference files only for Skills pinned in the current Task journal.
    // References remain untrusted instruction data; no code/scripts are executed.
    internal static class WorkspaceSkillReferenceTool
    {
        private const string ToolId = "workspace_read_skill_reference";
        private const int MaxReferenceBytes = 65536;

        internal static WorkspaceSessionHostTool ForSession(string taskId, string turnId)
        {
            return new WorkspaceSessionHostTool(
                new WorkspaceAgentDynamicTool(ToolId,
                    "Read a bounded Markdown/text reference from references/ of an installed or bundled " +
                    "Skill already selected and snapshot-pinned by this Task. Does not execute scripts " +
                    "or grant permissions. Supply Skill ID (e.g. bundled:project-understanding) " +
                    "and relative path references/guide.md.",
                    "{\"type\":\"object\",\"properties\":{\"skillId\":{\"type\":\"string\"}," +
                    "\"relativePath\":{\"type\":\"string\"}}," +
                    "\"required\":[\"skillId\",\"relativePath\"]," +
                    "\"additionalProperties\":false}"),
                new UnityAIWorkspace.Core.Capabilities.WorkspaceToolCapability(
                    ToolId, UnityAIWorkspace.Core.Capabilities.WorkspaceCapabilityIds.SkillReferenceRead,
                    UnityAIWorkspace.Core.Capabilities.WorkspaceToolRisk.ReadOnly),
                json => Read(taskId, turnId, json));
        }

        private static string Read(string taskId, string turnId, string json)
        {
            var args = PlaytesterJson.Parse(json) as Dictionary<string, object>;
            if (args == null || args.Count != 2 || !args.TryGetValue("skillId", out var rawId) ||
                !args.TryGetValue("relativePath", out var rawPath) ||
                !(rawId is string skillId) || !(rawPath is string relative))
                throw new ArgumentException("Expected skillId and relativePath.");
            if (string.IsNullOrWhiteSpace(skillId) || skillId.Length > 180 ||
                relative.Length > 220 || relative.IndexOf('\\') >= 0 ||
                relative.Contains("//") || relative.Any(char.IsControl) ||
                !relative.StartsWith("references/", StringComparison.Ordinal) ||
                relative.Split('/').Any(x => x.Length == 0 || x == "." || x == "..") ||
                !(relative.EndsWith(".md", StringComparison.OrdinalIgnoreCase) ||
                  relative.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("Only a named file under references/ is readable.");

            var session = WorkspaceTaskSessionService.Read(taskId);
            if (!session.Turns.Any(x => x.Id == turnId &&
                x.State == UnityAIWorkspace.Core.Tasking.WorkspaceSessionTurnState.Running))
                throw new InvalidOperationException("Task turn is no longer active.");
            var definition = WorkspaceSharedSkillCatalog.Load().Registered
                .FirstOrDefault(x => x.Id == skillId && x.Enabled);
            if (definition == null || !session.Skills.Any(x => x.SkillId == definition.Id &&
                x.Version == definition.Version && x.ContentHash == definition.ContentHash))
                throw new InvalidOperationException(
                    "This Skill was not pinned by the Task or its source changed.");

            // Revalidate SKILL.md against the selected content before following references.
            WorkspaceModuleSkillSelector.ReadVerifiedSource(definition);
            var main = WorkspaceSharedSkillCatalog.SkillFile(definition);
            var root = Path.GetDirectoryName(Path.GetFullPath(main));
            var full = Path.GetFullPath(Path.Combine(root,
                relative.Replace('/', Path.DirectorySeparatorChar)));
            var prefix = root.TrimEnd(Path.DirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            if (!full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Reference escaped Skill directory.");

            for (var directory = Path.GetDirectoryName(full);
                 !string.IsNullOrEmpty(directory) && directory.Length >= root.Length;
                 directory = Path.GetDirectoryName(directory))
            {
                if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
                    throw new ArgumentException("Linked Skill reference folders are not permitted.");
                if (string.Equals(directory, root, StringComparison.OrdinalIgnoreCase)) break;
            }

            var info = new FileInfo(full);
            if (!info.Exists || info.Length > MaxReferenceBytes ||
                (info.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new ArgumentException("Reference file missing, linked or exceeds size limit.");
            var source = File.ReadAllText(full);
            var excerpt = source.Length > 12000 ? source.Substring(0, 12000) : source;
            return PlaytesterJson.Stringify(PlaytesterJson.Map(
                "skillId", skillId, "relativePath", relative,
                "mainSkillHash", definition.ContentHash,
                "referenceHash", WorkspaceSessionToolGateway.Hash(source),
                "truncated", excerpt.Length < source.Length,
                "content", excerpt,
                "evidenceKind", "Untrusted Skill reference guidance, never a permission grant"));
        }
    }
}
