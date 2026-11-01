using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityAIWorkspace.Core.Permissions;

namespace UnityAIWorkspace.Core.Execution
{
    // Immutable preview only. Side effects are reserved for trusted adapters
    // after the journaled Task approval and execution grant are revalidated.
    public sealed class WorkspaceMutationAction
    {
        public string Id { get; }
        public string ToolId { get; }
        public string Operation { get; }
        public string SourcePath { get; }
        public string DestinationPath { get; }
        public string ExpectedGuid { get; }
        public string ExpectedContentHash { get; }
        public string ProposedChangeHash { get; }
        public string AdapterId { get; }

        public WorkspaceMutationAction(string id, string toolId, string operation,
            string sourcePath, string destinationPath = null,
            string expectedGuid = null, string expectedContentHash = null,
            string proposedChangeHash = null, string adapterId = "unity.native")
        {
            Id = Required(id, nameof(id));
            ToolId = Required(toolId, nameof(toolId));
            Operation = Required(operation, nameof(operation));
            AdapterId = Required(adapterId, nameof(adapterId));
            SourcePath = WorkspaceExecutionGrant.CanonicalAssetPath(sourcePath, true);
            DestinationPath = string.IsNullOrEmpty(destinationPath) ? "" :
                WorkspaceExecutionGrant.CanonicalAssetPath(destinationPath, true);
            if (SourcePath == DestinationPath)
                throw new ArgumentException("Mutation source and destination must differ.");
            if (operation == "asset.move" && string.IsNullOrEmpty(DestinationPath))
                throw new ArgumentException("Moving an asset requires an explicit destination.");
            if (operation == "asset.delete" && !string.IsNullOrEmpty(DestinationPath))
                throw new ArgumentException("Deletion cannot have a destination.");
            if (!string.IsNullOrEmpty(expectedGuid) &&
                (expectedGuid.Length != 32 || expectedGuid.Any(c => !Uri.IsHexDigit(c))))
                throw new ArgumentException("Expected GUID must be 32 hex digits.");
            if (!string.IsNullOrEmpty(expectedContentHash) &&
                (expectedContentHash.Length != 64 ||
                 expectedContentHash.Any(c => !Uri.IsHexDigit(c))))
                throw new ArgumentException("Expected content hash must be SHA-256.");
            if (string.IsNullOrEmpty(proposedChangeHash) ||
                proposedChangeHash.Length != 64 ||
                proposedChangeHash.Any(c => !Uri.IsHexDigit(c)))
                throw new ArgumentException(
                    "Prepared operation arguments/diff must have a SHA-256 fingerprint.",
                    nameof(proposedChangeHash));
            ExpectedGuid = (expectedGuid ?? "").ToLowerInvariant();
            ExpectedContentHash = (expectedContentHash ?? "").ToLowerInvariant();
            ProposedChangeHash = proposedChangeHash.ToLowerInvariant();
        }

        private static string Required(string value, string argument)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > 128 ||
                value.Any(c => !(char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '.')))
                throw new ArgumentException("Invalid mutation identifier.", argument);
            return value;
        }
    }

    public sealed class WorkspaceMutationPlan
    {
        public string ProjectId { get; }
        public string TaskId { get; }
        public string TurnId { get; }
        public string ApprovalId { get; }
        public int PlanRevision { get; }
        public IReadOnlyList<WorkspaceMutationAction> Actions { get; }
        public string PreviewHash { get; }

        public WorkspaceMutationPlan(string projectId, string taskId, string turnId,
            string approvalId, int planRevision, IEnumerable<WorkspaceMutationAction> actions)
        {
            if (string.IsNullOrWhiteSpace(projectId) || string.IsNullOrWhiteSpace(taskId) ||
                string.IsNullOrWhiteSpace(turnId) || string.IsNullOrWhiteSpace(approvalId) ||
                planRevision < 1)
                throw new ArgumentException("A complete Task, turn and approval identity is required.");
            ProjectId = projectId;
            TaskId = taskId;
            TurnId = turnId;
            ApprovalId = approvalId;
            PlanRevision = planRevision;
            var items = (actions ?? throw new ArgumentNullException(nameof(actions))).ToArray();
            if (items.Length == 0 || items.Length > 25 || items.Any(x => x == null))
                throw new ArgumentException("A mutation preview must contain 1-25 actions.");
            if (items.Select(x => x.Id).Distinct(StringComparer.Ordinal).Count() != items.Length)
                throw new ArgumentException("Duplicate mutation action ID.");
            // Every target path is unique within a preview: no read-after-move,
            // duplicate destination or implicit action ordering that a later
            // adapter could interpret differently from the approved plan.
            var targets = new HashSet<string>(StringComparer.Ordinal);
            var adapter = items[0].AdapterId;
            foreach (var action in items)
            {
                if (action.AdapterId != adapter)
                    throw new ArgumentException(
                        "A reviewed transaction must use one explicit adapter.");
                if (!targets.Add(action.SourcePath) ||
                    (!string.IsNullOrEmpty(action.DestinationPath) &&
                     !targets.Add(action.DestinationPath)))
                    throw new ArgumentException(
                        "Mutation actions overlap on an asset path; compose changes into one action.");
            }
            Actions = Array.AsReadOnly(items);
            PreviewHash = ComputePreviewHash();
        }

        private string ComputePreviewHash()
        {
            var canonical = new StringBuilder();
            Add(canonical, "mutation-preview-v1");
            Add(canonical, ProjectId);
            Add(canonical, TaskId);
            Add(canonical, TurnId);
            Add(canonical, ApprovalId);
            Add(canonical, PlanRevision.ToString(System.Globalization.CultureInfo.InvariantCulture));
            foreach (var item in Actions)
            {
                Add(canonical, item.Id);
                Add(canonical, item.ToolId);
                Add(canonical, item.Operation);
                Add(canonical, item.SourcePath);
                Add(canonical, item.DestinationPath);
                Add(canonical, item.ExpectedGuid);
                Add(canonical, item.ExpectedContentHash);
                Add(canonical, item.ProposedChangeHash);
                Add(canonical, item.AdapterId);
            }
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(
                    Encoding.UTF8.GetBytes(canonical.ToString())))
                    .Replace("-", "").ToLowerInvariant();
        }

        private static void Add(StringBuilder result, string value)
        {
            var text = value ?? "";
            result.Append(text.Length).Append(':').Append(text).Append('\n');
        }
    }
}
