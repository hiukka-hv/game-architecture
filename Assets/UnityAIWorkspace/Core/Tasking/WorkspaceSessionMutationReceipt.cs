using System;
using System.Runtime.Serialization;
using UnityAIWorkspace.Core.Permissions;

namespace UnityAIWorkspace.Core.Tasking
{
    // Detached journal evidence, never a command or executable permission.
    // An "applied" receipt is not a verified result.
    [DataContract]
    public sealed class WorkspaceSessionMutationReceipt
    {
        [DataMember(Order = 1)] public string Id;
        [DataMember(Order = 2)] public string TurnId;
        [DataMember(Order = 3)] public string ApprovalId;
        [DataMember(Order = 4)] public string ActionId;
        [DataMember(Order = 5)] public string ToolId;
        [DataMember(Order = 6)] public string Operation;
        [DataMember(Order = 7)] public string AdapterId;
        [DataMember(Order = 8)] public string PreviewHash;
        [DataMember(Order = 9)] public string SourcePath;
        [DataMember(Order = 10)] public string DestinationPath;
        [DataMember(Order = 11)] public string ExpectedGuid;
        [DataMember(Order = 12)] public string ExpectedContentHash;
        [DataMember(Order = 13)] public string ProposedChangeHash;
        [DataMember(Order = 14)] public string Status;
        [DataMember(Order = 15)] public string ResultGuid;
        [DataMember(Order = 16)] public string ResultContentHash;
        [DataMember(Order = 17)] public string BackupReference;
        [DataMember(Order = 18)] public string EvidenceReference;
        [DataMember(Order = 19)] public string Detail;
        [DataMember(Order = 20)] public string Utc;

        // "acknowledged" is a manual close-out without verified success.
        // It preserves unknown execution outcome and is never equivalent to "verified".
        public bool NeedsReconciliation =>
            Status == "reserved" || Status == "applied" || Status == "unknown";

        public bool SameIdentity(WorkspaceSessionMutationReceipt other) =>
            other != null &&
            Id == other.Id && TurnId == other.TurnId &&
            ApprovalId == other.ApprovalId && ActionId == other.ActionId &&
            ToolId == other.ToolId && Operation == other.Operation &&
            AdapterId == other.AdapterId && PreviewHash == other.PreviewHash &&
            SourcePath == other.SourcePath &&
            (DestinationPath ?? "") == (other.DestinationPath ?? "") &&
            (ExpectedGuid ?? "") == (other.ExpectedGuid ?? "") &&
            (ExpectedContentHash ?? "") == (other.ExpectedContentHash ?? "") &&
            ProposedChangeHash == other.ProposedChangeHash;

        public bool TargetsWithin(WorkspaceSessionMutationScope scope)
        {
            if (scope == null || scope.AssetRoots == null ||
                !scope.Operations.Contains(Operation)) return false;
            return InScope(SourcePath, scope) &&
                (string.IsNullOrEmpty(DestinationPath) ||
                 InScope(DestinationPath, scope));
        }

        private static bool InScope(string path, WorkspaceSessionMutationScope scope)
        {
            try
            {
                var canonical = WorkspaceExecutionGrant.CanonicalAssetPath(path, true);
                return scope.AssetRoots.Exists(root =>
                    canonical == root ||
                    canonical.StartsWith(root + "/", StringComparison.Ordinal));
            }
            catch (ArgumentException)
            {
                return false;
            }
        }
    }
}
