using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using UnityAIWorkspace.Core.Execution;
using UnityAIWorkspace.Core.Permissions;

namespace UnityAIWorkspace.Core.Tasking
{
    // Exact action manifest included in a journaled approval. Data only.
    // The digest is recomputed from this manifest and Task identity on every replay.
    [DataContract]
    public sealed class WorkspaceSessionMutationAction
    {
        [DataMember(Order = 1)] public string Id;
        [DataMember(Order = 2)] public string ToolId;
        [DataMember(Order = 3)] public string Operation;
        [DataMember(Order = 4)] public string SourcePath;
        [DataMember(Order = 5)] public string DestinationPath;
        [DataMember(Order = 6)] public string ExpectedGuid;
        [DataMember(Order = 7)] public string ExpectedContentHash;
        [DataMember(Order = 8)] public string ProposedChangeHash;
        [DataMember(Order = 9)] public string AdapterId;

        internal WorkspaceMutationAction ToAction() =>
            new WorkspaceMutationAction(Id, ToolId, Operation, SourcePath,
                DestinationPath, ExpectedGuid, ExpectedContentHash,
                ProposedChangeHash, AdapterId);

        internal bool Same(WorkspaceSessionMutationAction other) =>
            other != null && Id == other.Id && ToolId == other.ToolId &&
            Operation == other.Operation && SourcePath == other.SourcePath &&
            (DestinationPath ?? "") == (other.DestinationPath ?? "") &&
            (ExpectedGuid ?? "") == (other.ExpectedGuid ?? "") &&
            (ExpectedContentHash ?? "") == (other.ExpectedContentHash ?? "") &&
            ProposedChangeHash == other.ProposedChangeHash &&
            AdapterId == other.AdapterId;

        internal bool MatchesReceipt(WorkspaceSessionMutationReceipt receipt) =>
            receipt != null && Id == receipt.ActionId &&
            ToolId == receipt.ToolId && Operation == receipt.Operation &&
            SourcePath == receipt.SourcePath &&
            (DestinationPath ?? "") == (receipt.DestinationPath ?? "") &&
            (ExpectedGuid ?? "") == (receipt.ExpectedGuid ?? "") &&
            (ExpectedContentHash ?? "") == (receipt.ExpectedContentHash ?? "") &&
            ProposedChangeHash == receipt.ProposedChangeHash &&
            AdapterId == receipt.AdapterId;
    }

    // Optional, journaled mutation scope. No scope means legacy read-only.
    // Storing it is not an authorization or permission to run Unity commands.
    [DataContract]
    public sealed class WorkspaceSessionMutationScope
    {
        [DataMember(Order = 1)] public string PreviewHash;
        [DataMember(Order = 2)] public string AdapterId;
        [DataMember(Order = 3)] public List<string> Operations = new List<string>();
        [DataMember(Order = 4)] public List<string> AssetRoots = new List<string>();
        [DataMember(Order = 5)] public int ActionCount;
        [DataMember(Order = 6, EmitDefaultValue = false)]
        public List<WorkspaceSessionMutationAction> Actions;

        public void Validate()
        {
            if (string.IsNullOrEmpty(PreviewHash) || PreviewHash.Length != 64 ||
                PreviewHash.Any(c => !((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))))
                throw new InvalidOperationException("Mutation scope requires lowercase SHA-256 preview.");
            if (string.IsNullOrWhiteSpace(AdapterId) || AdapterId.Length > 128 ||
                AdapterId.Any(c => !(char.IsLetterOrDigit(c) ||
                    c == '_' || c == '-' || c == '.')))
                throw new InvalidOperationException("Mutation scope requires a valid Adapter ID.");
            if (ActionCount < 1 || ActionCount > 25 ||
                Operations == null || AssetRoots == null ||
                Operations.Count == 0 || Operations.Count > 32 ||
                AssetRoots.Count == 0 || AssetRoots.Count > 16 ||
                Actions == null || Actions.Count != ActionCount ||
                Actions.Any(x => x == null) ||
                Operations.Any(x => string.IsNullOrWhiteSpace(x) || x.Length > 128 ||
                    x.Any(c => !(char.IsLetterOrDigit(c) ||
                        c == '_' || c == '-' || c == '.'))) ||
                Operations.Distinct(StringComparer.Ordinal).Count() != Operations.Count ||
                AssetRoots.Distinct(StringComparer.Ordinal).Count() != AssetRoots.Count)
                throw new InvalidOperationException("Mutation scope is incomplete or too broad.");

            foreach (var root in AssetRoots)
            {
                WorkspaceExecutionGrant.CanonicalAssetPath(root, false);
                if (root == "Assets/UnityAIWorkspace" ||
                    root.StartsWith("Assets/UnityAIWorkspace/", StringComparison.Ordinal))
                    throw new InvalidOperationException(
                        "Task mutation scope cannot authorize Workspace source changes.");
            }

            foreach (var item in Actions)
            {
                var action = item.ToAction();
                if (action.AdapterId != AdapterId ||
                    !Operations.Contains(action.Operation, StringComparer.Ordinal) ||
                    !InScope(action.SourcePath) ||
                    (!string.IsNullOrEmpty(action.DestinationPath) &&
                     !InScope(action.DestinationPath)) ||
                    action.SourcePath == "Assets/UnityAIWorkspace" ||
                    action.SourcePath.StartsWith("Assets/UnityAIWorkspace/", StringComparison.Ordinal) ||
                    (!string.IsNullOrEmpty(action.DestinationPath) &&
                     action.DestinationPath.StartsWith("Assets/UnityAIWorkspace/", StringComparison.Ordinal)))
                    throw new InvalidOperationException(
                        "A proposed mutation action exceeds the declared review scope.");
            }
        }

        public WorkspaceMutationPlan VerifiedPlan(
            string projectId, string taskId, WorkspaceSessionApproval approval)
        {
            if (approval == null) throw new ArgumentNullException(nameof(approval));
            Validate();
            var plan = new WorkspaceMutationPlan(projectId, taskId,
                approval.TurnId, approval.Id, approval.PlanRevision,
                Actions.Select(x => x.ToAction()));
            if (!string.Equals(plan.PreviewHash, PreviewHash, StringComparison.Ordinal))
                throw new InvalidOperationException(
                    "Journaled mutation actions no longer match the reviewed preview SHA-256.");
            return plan;
        }

        public bool SameScope(WorkspaceSessionMutationScope other) =>
            other != null && Actions != null && other.Actions != null &&
            PreviewHash == other.PreviewHash &&
            AdapterId == other.AdapterId &&
            ActionCount == other.ActionCount &&
            Operations.SequenceEqual(other.Operations) &&
            AssetRoots.SequenceEqual(other.AssetRoots) &&
            Actions.Count == other.Actions.Count &&
            !Actions.Where((x, i) => !x.Same(other.Actions[i])).Any();

        private bool InScope(string path) =>
            AssetRoots.Any(root =>
                path == root || path.StartsWith(root + "/", StringComparison.Ordinal));
    }
}
