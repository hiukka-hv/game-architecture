using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using UnityAIWorkspace.Core.Tasking;
using UnityAIWorkspace.Core.Capabilities;
using UnityAIWorkspace.Core.Permissions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace UnityAIWorkspace.Editor
{
    internal sealed class WorkspaceSessionHostTool
    {
        internal WorkspaceAgentDynamicTool Definition { get; }
        internal WorkspaceToolCapability Declaration { get; }
        internal string Capability => Declaration.CapabilityId;
        internal Func<string, string> Execute { get; }
        internal bool SuppliesObservation { get; }
        internal string AdapterId { get; }

        internal WorkspaceSessionHostTool(WorkspaceAgentDynamicTool definition,
            WorkspaceToolCapability declaration, Func<string, string> execute,
            bool suppliesObservation = true, string adapterId = "unity.native")
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            Declaration = declaration ?? throw new ArgumentNullException(nameof(declaration));
            if (!string.Equals(Definition.Id, Declaration.ToolId, StringComparison.Ordinal))
                throw new ArgumentException("Tool definition and capability ID do not match.");
            Execute = execute ?? throw new ArgumentNullException(nameof(execute));
            SuppliesObservation = suppliesObservation;
            AdapterId = string.IsNullOrWhiteSpace(adapterId) ?
                throw new ArgumentException("Tool adapter ID is required.", nameof(adapterId)) : adapterId;
        }
    }

    internal static class WorkspaceSessionToolCatalog
    {
        // Stable Tool IDs live at registration, never in Module or Task routing logic.
        private static readonly WorkspaceSessionHostTool[] baseTools =
        {
            new WorkspaceSessionHostTool(new WorkspaceAgentDynamicTool(
                "workspace_unity_editor_snapshot",
                "Read current Unity Editor state and bounded object/component metadata from loaded scenes. " +
                "No writes, Play Mode control, native commands, private properties or gameplay verification.",
                "{\"type\":\"object\",\"properties\":{},\"additionalProperties\":false}"),
                new WorkspaceToolCapability("workspace_unity_editor_snapshot",
                    WorkspaceCapabilityIds.UnityEditorInspect, WorkspaceToolRisk.ReadOnly), ReadEditor),
            new WorkspaceSessionHostTool(WorkspaceProjectMemoryService.ProposalDefinition,
                new WorkspaceToolCapability(WorkspaceProjectMemoryService.ProposalToolId,
                    WorkspaceCapabilityIds.ProjectMemoryPropose, WorkspaceToolRisk.WorkspaceData),
                _ => throw new InvalidOperationException("Memory proposal requires a bound Task."),
                false, "workspace.internal")
        };

        private static readonly WorkspaceSessionHostTool[] tools = baseTools
            .Concat(WorkspaceProjectReadTools.Create())
            .Concat(new[] { WorkspaceSourceSearchTool.Create(), WorkspacePrefabInspectTool.Create(),
                WorkspaceSerializedAssetReadTool.Create(), WorkspaceBuildSettingsReadTool.Create() }).ToArray();

        // Registry mirrors the exact executable host registrations; no separate
        // hand-maintained Tool-to-adapter map can silently drift.
        private static readonly WorkspaceSessionHostTool[] catalog = tools
            .Concat(new[] {
                WorkspaceSkillReferenceTool.ForSession("", ""),
                WorkspaceTextChangeProposalTool.ForSession("", "")
            }).ToArray();

        internal static readonly WorkspaceCapabilityRegistry Registry =
            new WorkspaceCapabilityRegistry(catalog.Select(x =>
                new WorkspaceCapabilityRegistration(x.Definition.Id,
                    x.Declaration.CapabilityId, x.AdapterId, x.Declaration.Risk,
                    x.Definition.Description)).Concat(new[] {
                WorkspaceNativeTextCommitAdapter.Registration }));

        internal static IReadOnlyList<WorkspaceSessionHostTool> All =>
            Array.AsReadOnly(catalog);

        internal static IEnumerable<WorkspaceSessionHostTool> ForSession(string taskId, string turnId) =>
            tools.Select(x => x.Definition.Id == WorkspaceProjectMemoryService.ProposalToolId
                ? new WorkspaceSessionHostTool(x.Definition, x.Declaration,
                    args => WorkspaceProjectMemoryService.PrepareProposal(taskId, turnId, args),
                    false, "workspace.internal")
                : x)
                .Concat(new[] {
                    WorkspaceSkillReferenceTool.ForSession(taskId, turnId),
                    WorkspaceTextChangeProposalTool.ForSession(taskId, turnId)
                });

        internal static bool IsObservation(string toolId) =>
            catalog.Any(x => x.Definition.Id == toolId && x.SuppliesObservation);

        private static string ReadEditor(string arguments)
        {
            var parsed = PlaytesterJson.Parse(arguments) as Dictionary<string, object>;
            if (parsed == null || parsed.Count != 0)
                throw new ArgumentException("Editor snapshot takes an empty arguments object.");
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Editor inspection requires idle Edit Mode.");
            var scenes = new List<object>();
            var objects = new List<object>();
            var queue = new Queue<Transform>();
            for (var i = 0; i < Math.Min(16, EditorSceneManager.sceneCount); i++)
            {
                var scene = EditorSceneManager.GetSceneAt(i);
                scenes.Add(PlaytesterJson.Map("name", Bounded(scene.name, 120),
                    "path", scene.path, "loaded", scene.isLoaded, "dirty", scene.isDirty,
                    "dependencyHash", string.IsNullOrEmpty(scene.path) ? "" :
                        AssetDatabase.GetAssetDependencyHash(scene.path).ToString()));
                if (scene.isLoaded)
                    foreach (var root in scene.GetRootGameObjects()) queue.Enqueue(root.transform);
            }
            while (queue.Count > 0 && objects.Count < 32)
            {
                var transform = queue.Dequeue();
                var components = transform.GetComponents<Component>();
                objects.Add(PlaytesterJson.Map("name", Bounded(transform.name, 120),
                    "instanceId", transform.gameObject.GetInstanceID(),
                    "parentInstanceId", transform.parent == null ? 0 : transform.parent.gameObject.GetInstanceID(),
                    "active", transform.gameObject.activeInHierarchy,
                    "components", components.Take(6).Select(x =>
                        x == null ? "MissingComponent" : Bounded(x.GetType().Name, 80)).ToArray(),
                    "componentsTruncated", components.Length > 6));
                foreach (Transform child in transform) queue.Enqueue(child);
            }
            return PlaytesterJson.Stringify(PlaytesterJson.Map(
                "projectId", WorkspaceProjectIdentity.ProjectId,
                "utc", DateTime.UtcNow.ToString("o"), "unityVersion", Application.unityVersion,
                "mode", "Edit", "scenes", scenes, "objects", objects,
                "truncated", queue.Count > 0 || EditorSceneManager.sceneCount > 16,
                "evidenceKind", "Editor structural observation; no gameplay or behavioral verification"));
        }

        private static string Bounded(string text, int max) =>
            text == null ? "" : text.Substring(0, Math.Min(max, text.Length));
    }

    // One shared host gateway, scoped to a granted session plan and local Agent turn.
    internal sealed class WorkspaceSessionToolGateway
    {
        private readonly string projectId, taskId, turnId, approvalId;
        internal const int MaxExecutionCalls = 12;
        // Permit a bounded correction allowance for invalid read-only requests.
        // Mutation/workspace-data failures never receive this allowance.
        private const int MaxReadArgumentCorrections = 12;
        private const string InvalidArgumentsPrefix = "Invalid Tool arguments: ";

        private readonly int mainThread;
        private readonly WorkspaceTaskSessionStore store;
        private readonly Dictionary<string, WorkspaceSessionHostTool> registered;
        internal IReadOnlyList<WorkspaceAgentDynamicTool> Definitions =>
            registered.Values.Select(x => x.Definition).ToArray();

        internal WorkspaceSessionToolGateway(string projectId, string taskId, string turnId,
            string approvalId, WorkspaceTaskSessionStore store,
            IEnumerable<WorkspaceSessionHostTool> tools)
        {
            this.projectId = projectId; this.taskId = taskId; this.turnId = turnId;
            this.approvalId = approvalId; this.store = store;
            mainThread = Thread.CurrentThread.ManagedThreadId;
            registered = tools.ToDictionary(x => x.Definition.Id, StringComparer.Ordinal);
        }

        internal WorkspaceAgentToolReply Invoke(string callId, string toolId, string argumentsJson)
        {
            if (Thread.CurrentThread.ManagedThreadId != mainThread)
                throw new InvalidOperationException("Unity Tools must run on the Editor main thread.");
            if (string.IsNullOrWhiteSpace(callId) || callId.Length > 256 ||
                string.IsNullOrWhiteSpace(argumentsJson) || argumentsJson.Length > 12000 ||
                !registered.TryGetValue(toolId ?? "", out var tool))
                return Reply(false, "Tool request is outside the registered scope.");
            var session = store.Read(projectId, taskId);
            var approval = session.Approvals.FirstOrDefault(x => x.Id == approvalId);
            var turn = session.Turns.FirstOrDefault(x => x.Id == turnId);
            if (session.Archived || session.StopRequested(turnId) ||
                turn == null || turn.State != WorkspaceSessionTurnState.Running ||
                approval == null || approval.Decision != "granted" || approval.TurnId != turnId ||
                !approval.ToolIds.Contains(toolId) ||
                DateTime.Parse(approval.ExpiresUtc, null, System.Globalization.DateTimeStyles.RoundtripKind) <= DateTime.UtcNow)
                return Reply(false, "Tool permission is missing, expired, stopped or no longer active.");
            var registeredCapability = WorkspaceSessionToolCatalog.Registry.ByTool(toolId);
            if (registeredCapability == null || !registeredCapability.Available ||
                registeredCapability.CapabilityId != tool.Capability ||
                registeredCapability.Risk != tool.Declaration.Risk ||
                registeredCapability.AdapterId != tool.AdapterId)
                return Reply(false, "Tool capability registration is unavailable or inconsistent.");
            var permission = WorkspaceToolPermissionPolicy.Evaluate(tool.Declaration, approval.ToolIds);
            if (!permission.Allowed) return Reply(false, permission.Reason);
            var id = Hash(turnId + "\n" + callId);
            var existing = session.ToolReceipts.FirstOrDefault(x => x.Id == id);
            if (existing != null)
            {
                if (existing.ToolId != toolId || existing.ArgumentsJson != argumentsJson)
                    return Reply(false, "Call ID reused with different arguments.");
                return existing.Disposition == "executed" ?
                    Reply(true, EvidenceText(existing)) :
                    Reply(false, "Prior Tool outcome is unresolved or blocked; no replay performed.");
            }
            var receipts = session.ToolReceipts.Where(x => x.TurnId == turnId).ToArray();
            int invalidReads = receipts.Count(x => x.Disposition == "blocked" &&
                x.Content != null && x.Content.StartsWith(InvalidArgumentsPrefix, StringComparison.Ordinal) &&
                registered.TryGetValue(x.ToolId, out var priorTool) &&
                priorTool.Declaration.Risk == WorkspaceToolRisk.ReadOnly);
            if (receipts.Length >= MaxExecutionCalls + MaxReadArgumentCorrections ||
                receipts.Length - invalidReads >= MaxExecutionCalls ||
                session.ToolReceipts.Any(x => x.TurnId == turnId &&
                    (x.Disposition == "reserved" || x.Disposition == "unknown")))
                return Reply(false, "Tool budget reached or an earlier result needs review.");
            var receipt = new WorkspaceSessionToolReceipt
            {
                Id = id, TurnId = turnId, ToolId = toolId, CallId = callId,
                ArgumentsJson = argumentsJson, Disposition = "reserved", ApprovalId = approvalId
            };
            store.RecordTool(projectId, taskId, session.Revision, receipt);
            var started = false;
            try
            {
                if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                    throw new InvalidOperationException("Unity is reloading.");
                started = true;
                var content = tool.Execute(argumentsJson);
                if (string.IsNullOrEmpty(content) || content.Length > 30000)
                    throw new InvalidOperationException("Observation exceeds the result budget.");
                receipt.Content = content;
                receipt.ContentHash = Hash(content);
                receipt.SourceRevision = receipt.ContentHash;
                receipt.Disposition = "executed";
            }
            catch (ArgumentException ex)
            {
                receipt.Disposition = "blocked";
                receipt.Content = InvalidArgumentsPrefix + ex.Message;
            }
            catch (Exception ex)
            {
                receipt.Disposition = tool.Declaration.Risk == WorkspaceToolRisk.ReadOnly || !started ?
                    "blocked" : "unknown";
                receipt.Content = "Tool failed: " + ex.GetType().Name + ". No automatic retry.";
            }
            session = store.Read(projectId, taskId);
            store.RecordTool(projectId, taskId, session.Revision, receipt);
            return Reply(receipt.Disposition == "executed", EvidenceText(receipt));
        }

        private static string EvidenceText(WorkspaceSessionToolReceipt receipt) =>
            "Evidence: session-tool:" + receipt.Id + ":" + receipt.ContentHash + "\n" + receipt.Content;

        internal static string Hash(string text)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text)))
                    .Replace("-", "").ToLowerInvariant();
        }

        private static WorkspaceAgentToolReply Reply(bool success, string text) =>
            new WorkspaceAgentToolReply { Success = success, Text = text };
    }
}
