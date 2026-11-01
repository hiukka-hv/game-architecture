using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;

namespace UnityAIWorkspace.Editor
{
    // Shared Task preflight. Every executable module must pass this gate,
    // never silently omit Project Knowledge when the index is absent/stale.
    // There is currently no registered module executor.
    internal static class WorkspaceKnowledgeReadinessService
    {
        private static string Key =>
            "UnityAIWorkspace." + WorkspaceProjectIdentity.ProjectId + ".Knowledge.DetailsSourceRevision";

        internal static bool StructuralCurrent
        {
            get
            {
                var snapshot = WorkspaceKnowledgeInventoryService.Latest;
                return snapshot != null && WorkspaceTaskContextService.HasIndex &&
                    EditorPrefs.GetString(Key, "") == snapshot.revision;
            }
        }

        internal static async Task PrepareTaskContextAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // Manual sync preserves the saved inventory. Source-current facts
            // and targeted discovery remain available without a full scan.
            if (!WorkspaceKnowledgeInventoryService.AutoSync)
            {
                return;
            }
            if (!StructuralCurrent || WorkspaceKnowledgeInventoryService.Busy)
            {
                await EnsureTaskReadyAsync(cancellationToken);
            }
        }

        internal static async Task EnsureTaskReadyAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await WorkspaceKnowledgeInventoryService.EnsureReadyAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            var snapshot = WorkspaceKnowledgeInventoryService.Latest;
            if (snapshot == null || string.IsNullOrWhiteSpace(snapshot.revision))
                throw new InvalidOperationException("Project inventory has no verified revision.");
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException(
                    "Project structural analysis needs idle Edit Mode.");
            bool current = false;
            if (WorkspaceTaskContextService.HasIndex &&
                EditorPrefs.GetString(Key, "") == snapshot.revision)
            {
                try
                {
                    var index = WorkspaceProjectIntelligence.Load();
                    current = index.projectId == WorkspaceProjectIdentity.ProjectId &&
                        index.assets.TrueForAll(WorkspaceProjectIntelligence.IsCurrent);
                }
                catch (Exception) { current = false; }
            }
            if (!current)
            {
                var index = WorkspaceProjectIntelligence.Build();
                WorkspaceProjectIntelligence.Save(index);
                EditorPrefs.SetString(Key, snapshot.revision);
            }
        }
    }
}
