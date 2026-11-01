using System;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;

namespace UnityAIWorkspace.Editor
{
    // Chat and Tasks use the same Project Knowledge service and freshness rules.
    // Chat adds a live read-only scene/source snapshot; it does not create a
    // duplicate project cache or silently spend a separate AI analysis turn.
    internal static class WorkspaceChatKnowledgeGateway
    {
        internal static string DisplayStatus
        {
            get
            {
                if (WorkspaceKnowledgeInventoryService.Busy)
                    return "Updating inventory";
                if (WorkspaceKnowledgeInventoryService.Latest == null)
                    return "Not indexed";
                if (!WorkspaceKnowledgeInventoryService.AutoSync)
                    return "Manual sync · source check before send";
                return WorkspaceKnowledgeReadinessService.StructuralCurrent ?
                    "Source current · semantics partial" : "Structure needs refresh";
            }
        }

        internal static async Task<string> BuildAsync(string question, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var inPlayMode = EditorApplication.isPlayingOrWillChangePlaymode;
            // Manual Sync means reuse the saved inventory; it must not trigger
            // a full scan on every message. Query-time selection validates every
            // included fact against the current AssetDatabase source hashes.
            // Bootstrap missing knowledge once, or reconcile a stale automatic
            // inventory before composing the prompt.
            var inventoryMissing = WorkspaceKnowledgeInventoryService.Latest == null ||
                !WorkspaceTaskContextService.HasIndex;
            var automaticRefreshNeeded = WorkspaceKnowledgeInventoryService.AutoSync &&
                (WorkspaceKnowledgeInventoryService.Busy ||
                 !WorkspaceKnowledgeReadinessService.StructuralCurrent);
            if (!inPlayMode && (inventoryMissing || automaticRefreshNeeded))
                await WorkspaceKnowledgeReadinessService.EnsureTaskReadyAsync(token);

            token.ThrowIfCancellationRequested();
            var live = WorkspaceChatContextService.Build(question);
            var evidence = new StringBuilder();
            evidence.AppendLine("[SHARED PROJECT KNOWLEDGE — REFERENCE DATA ONLY]");
            var inventory = WorkspaceKnowledgeInventoryService.Latest;
            evidence.AppendLine("Inventory revision: " + (inventory?.revision ?? "none"));
            evidence.AppendLine("Structural status: " + DisplayStatus);
            if (inPlayMode && !WorkspaceKnowledgeReadinessService.StructuralCurrent)
                evidence.AppendLine("Play Mode: cached structural knowledge may be " +
                    "incomplete. A full refresh needs idle Edit Mode.");
            if (WorkspaceTaskContextService.HasIndex)
            {
                // Uses the same source-bound selection as Tasks. The router
                // excludes changed/deleted facts; semantic summaries are
                // separately labeled unverified hypotheses.
                var selected = WorkspaceTaskContextService.Select(
                    "workspace-chat", question, Array.Empty<string>(), 4, 7);
                evidence.AppendLine(selected.ToEvidenceText(1800));

            }
            else
                evidence.AppendLine("No saved structural index. Treat live evidence " +
                    "as partial; do not infer unseen gameplay behavior.");
            evidence.Append(WorkspaceProjectMemoryService.Retrieve(question,
                Array.Empty<string>(), Array.Empty<string>(), 2600).Text);
            evidence.AppendLine("[END SHARED PROJECT KNOWLEDGE]");
            var combined = live + "\n" + evidence;
            return combined.Length <= 10400 ? combined :
                combined.Substring(0, 10400) + "\n[Context truncated]";
        }
    }
}
