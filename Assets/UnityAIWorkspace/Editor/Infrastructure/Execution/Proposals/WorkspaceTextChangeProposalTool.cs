using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityAIWorkspace.Core.Capabilities;
using UnityAIWorkspace.Core.Tasking;

namespace UnityAIWorkspace.Editor
{
    [Serializable]
    internal sealed class WorkspaceTextChangeProposal
    {
        public string ProjectId;
        public string TaskId;
        public string TurnId;
        public string ActionId;
        public string Operation;
        public string Path;
        public string ExpectedGuid;
        public string ExpectedContentHash;
        public string ProposedChangeHash;
        public string Rationale;
        public string Preview;
        public string Utc;
    }

    // Agent may prepare a text change in private WorkspaceData only.
    // It cannot edit an asset, grant permission, approve a Task or dispatch a commit.
    internal static class WorkspaceTextChangeProposalTool
    {
        internal const string ToolId = "workspace_propose_text_change";
        private const int MaxProposalsPerTurn = 20;
        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        internal static WorkspaceSessionHostTool ForSession(string taskId, string turnId) =>
            new WorkspaceSessionHostTool(new WorkspaceAgentDynamicTool(
                ToolId,
                "PROPOSAL ONLY: prepare exact UTF-8 text for a new/existing game C#, JSON, markdown " +
                "or supported text asset. Save payload outside Unity Assets and return a small before/after preview. " +
                "NO Unity project files are changed; no write approval is granted. Requires existing Assets parent.",
                "{\"type\":\"object\",\"properties\":{\"path\":{\"type\":\"string\"}," +
                "\"content\":{\"type\":\"string\"},\"rationale\":{\"type\":\"string\"}}," +
                "\"required\":[\"path\",\"content\",\"rationale\"]," +
                "\"additionalProperties\":false}"),
                new WorkspaceToolCapability(ToolId,
                    WorkspaceCapabilityIds.ProjectTextChangePropose,
                    WorkspaceToolRisk.WorkspaceData),
                args => Prepare(taskId, turnId, args), false, "workspace.internal");

        internal static string Prepare(string taskId, string turnId, string arguments)
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Text proposal requires idle Unity Edit Mode.");
            var fields = PlaytesterJson.Parse(arguments) as Dictionary<string, object>;
            if (fields == null || fields.Count != 3 ||
                fields.Keys.Any(x => x != "path" && x != "content" && x != "rationale") ||
                !(fields["path"] is string requested) ||
                !(fields["content"] is string proposed) ||
                !(fields["rationale"] is string rationale) ||
                string.IsNullOrWhiteSpace(rationale) || rationale.Length > 1000)
                throw new ArgumentException("Expected exact path, content and rationale.");

            var current = WorkspaceTaskSessionService.Read(taskId);
            if (current == null || current.ProjectId != WorkspaceProjectIdentity.ProjectId ||
                current.Archived || current.StopRequested(turnId) ||
                !current.Turns.Any(x => x.Id == turnId &&
                    x.State == WorkspaceSessionTurnState.Running))
                throw new InvalidOperationException("A running Task turn is required.");
            var path = WorkspaceMutationPreflight.ExactGamePath(requested);
            if (!WorkspaceMutationPreflight.IsTextFile(path))
                throw new ArgumentException("Proposals require supported text file extensions.");
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(parent))
                throw new ArgumentException("Proposed file parent must already exist in Assets.");

            var physical = WorkspaceMutationPreflight.PhysicalPath(path);
            var info = new FileInfo(physical);
            var exists = info.Exists;
            if ((exists && info.Length > WorkspacePreparedTextChanges.MaxBytes) ||
                (exists && (info.Attributes & FileAttributes.ReparsePoint) != 0) ||
                (!exists && (File.Exists(physical + ".meta") ||
                 !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(path)))))
                throw new InvalidOperationException("Invalid, linked, oversized or orphaned source asset.");

            var guid = exists ? AssetDatabase.AssetPathToGUID(path) : "";
            if (exists && string.IsNullOrEmpty(guid))
                throw new InvalidOperationException("Existing source has no AssetDatabase GUID.");
            if (proposed.Length == 0 || proposed.Length > 9000)
                throw new ArgumentException("Tool text must be 1-9000 characters.");

            var beforeBytes = exists ? File.ReadAllBytes(physical) : Array.Empty<byte>();
            var before = StrictUtf8.GetString(beforeBytes);
            var proposedBytes = StrictUtf8.GetBytes(proposed);
            if (proposedBytes.Length > WorkspacePreparedTextChanges.MaxBytes ||
                before == proposed)
                throw new ArgumentException("Proposed text is identical or exceeds the size budget.");

            var oldHash = exists ? WorkspacePreparedTextChanges.Hash(beforeBytes) : "";
            var newHash = WorkspacePreparedTextChanges.Hash(proposedBytes);
            var id = WorkspaceSessionToolGateway.Hash(turnId + "\n" + path + "\n" +
                oldHash + "\n" + newHash).Substring(0, 32);
            var folder = ProposalFolder(current.ProjectId, taskId, turnId);
            var recordPath = Path.Combine(folder, id + ".json");

            if (File.Exists(recordPath))
            {
                var existing = JsonUtility.FromJson<WorkspaceTextChangeProposal>(
                    File.ReadAllText(recordPath));
                if (existing == null || existing.Path != path ||
                    existing.ProposedChangeHash != newHash ||
                    existing.ExpectedContentHash != oldHash)
                    throw new InvalidDataException("Existing proposal metadata differs; no overwrite.");
                WorkspacePreparedTextChanges.ReadVerified(current.ProjectId,
                    taskId, turnId, id, newHash);
                return Format(existing);
            }
            if (Directory.Exists(folder) &&
                Directory.EnumerateFiles(folder, "*.json", SearchOption.TopDirectoryOnly)
                    .Take(MaxProposalsPerTurn).Count() >= MaxProposalsPerTurn)
                throw new InvalidOperationException("Per-turn text proposal budget reached.");

            var storedHash = WorkspacePreparedTextChanges.Prepare(
                current.ProjectId, taskId, turnId, id, proposed);
            if (storedHash != newHash)
                throw new InvalidDataException("Prepared payload differs from proposed bytes.");
            var item = new WorkspaceTextChangeProposal
            {
                ProjectId = current.ProjectId, TaskId = taskId, TurnId = turnId,
                ActionId = id, Operation = exists ? "file.edit" : "file.create",
                Path = path, ExpectedGuid = guid, ExpectedContentHash = oldHash,
                ProposedChangeHash = newHash, Rationale = rationale,
                Preview = Preview(before, proposed),
                Utc = DateTime.UtcNow.ToString("o")
            };
            Directory.CreateDirectory(folder);
            WorkspaceStoragePaths.WriteAtomic(recordPath, JsonUtility.ToJson(item, true));
            return Format(item);
        }

        internal static IReadOnlyList<WorkspaceTextChangeProposal> List(string taskId)
        {
            var current = WorkspaceTaskSessionService.Read(taskId);
            if (current == null || current.ProjectId != WorkspaceProjectIdentity.ProjectId)
                return Array.Empty<WorkspaceTextChangeProposal>();
            var root = Path.Combine(WorkspaceStoragePaths.DataRoot, "Execution", "Proposals",
                current.ProjectId, taskId);
            if (!Directory.Exists(root)) return Array.Empty<WorkspaceTextChangeProposal>();
            var result = new List<WorkspaceTextChangeProposal>();
            foreach (var turnFolder in Directory.EnumerateDirectories(root).Take(40))
                foreach (var path in Directory.EnumerateFiles(turnFolder, "*.json").Take(25))
                {
                    try
                    {
                        var item = JsonUtility.FromJson<WorkspaceTextChangeProposal>(
                            File.ReadAllText(path));
                        if (item != null && item.ProjectId == current.ProjectId &&
                            item.TaskId == taskId &&
                            Path.GetFileNameWithoutExtension(path) == item.ActionId &&
                            Path.GetFileName(turnFolder) == item.TurnId)
                            result.Add(item);
                    }
                    catch (IOException) { /* An incomplete proposal is not evidence. */ }
                    catch (ArgumentException) { /* Fail closed for malformed proposal. */ }
                }
            return result.OrderByDescending(x => x.Utc, StringComparer.Ordinal)
                .Take(20).ToArray();
        }

        private static string ProposalFolder(string project, string task, string turn) =>
            Path.Combine(WorkspaceStoragePaths.DataRoot, "Execution", "Proposals",
                project, task, turn);

        private static string Format(WorkspaceTextChangeProposal item) =>
            PlaytesterJson.Stringify(PlaytesterJson.Map(
                "status", "proposed-not-applied", "operation", item.Operation,
                "path", item.Path, "actionId", item.ActionId,
                "expectedGuid", item.ExpectedGuid,
                "expectedSourceSha256", item.ExpectedContentHash,
                "proposedContentSha256", item.ProposedChangeHash,
                "preview", item.Preview, "rationale", item.Rationale,
                "warning", "No Unity asset was edited; this proposal does not grant execution permission."));

        private static string Preview(string previous, string proposed)
        {
            var oldLines = previous.Replace("\r\n", "\n").Split('\n');
            var newLines = proposed.Replace("\r\n", "\n").Split('\n');
            var first = 0;
            while (first < oldLines.Length && first < newLines.Length &&
                oldLines[first] == newLines[first]) first++;
            var oldEnd = oldLines.Length;
            var newEnd = newLines.Length;
            while (oldEnd > first && newEnd > first &&
                oldLines[oldEnd - 1] == newLines[newEnd - 1])
            {
                oldEnd--; newEnd--;
            }
            var preview = new StringBuilder("Changed region starts at line " +
                (first + 1) + ". Before lines: " + oldLines.Length +
                "; after lines: " + newLines.Length + ".\n");
            for (var i = first; i < Math.Min(oldEnd, first + 8); i++)
                Append(preview, "-", oldLines[i], i + 1);
            if (oldEnd - first > 8) preview.Append("- … additional removed/changed lines omitted\n");
            for (var i = first; i < Math.Min(newEnd, first + 8); i++)
                Append(preview, "+", newLines[i], i + 1);
            if (newEnd - first > 8) preview.Append("+ … additional added/changed lines omitted\n");
            return preview.ToString();
        }

        private static void Append(StringBuilder output, string prefix, string line, int index)
        {
            var bounded = line.Length > 220 ? line.Substring(0, 220) + "…" : line;
            output.Append(prefix).Append(index).Append(": ").Append(bounded).Append('\n');
        }
    }
}
