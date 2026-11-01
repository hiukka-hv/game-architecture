using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityAIWorkspace.Core.Execution
{
    // Provider-neutral classification of work. This is metadata/routing only;
    // no backend is granted filesystem or Editor permissions by selection.
    public enum WorkspaceExecutionSurface
    {
        ProjectFiles = 1,
        UnityEditor = 2
    }

    public sealed class WorkspaceExecutionBackendDescriptor
    {
        public string BackendId { get; }
        public WorkspaceExecutionSurface Surface { get; }
        public bool Available { get; }
        public string BlockReason { get; }

        public WorkspaceExecutionBackendDescriptor(string backendId,
            WorkspaceExecutionSurface surface, bool available, string blockReason)
        {
            if (string.IsNullOrWhiteSpace(backendId) || backendId.Length > 128 ||
                backendId.Any(c => !(char.IsLetterOrDigit(c) || c == '_' ||
                                     c == '.' || c == '-')))
                throw new ArgumentException("Invalid execution backend identity.", nameof(backendId));
            if (!Enum.IsDefined(typeof(WorkspaceExecutionSurface), surface))
                throw new ArgumentOutOfRangeException(nameof(surface));
            if (!available && string.IsNullOrWhiteSpace(blockReason))
                throw new ArgumentException(
                    "Unavailable execution backend requires a concrete reason.");
            BackendId = backendId;
            Surface = surface;
            Available = available;
            BlockReason = blockReason ?? "";
        }
    }

    public sealed class WorkspaceExecutionRouteDecision
    {
        public WorkspaceExecutionSurface Surface { get; }
        public string BackendId { get; }
        public bool Available { get; }
        public string Reason { get; }

        public WorkspaceExecutionRouteDecision(WorkspaceExecutionSurface surface,
            string backendId, bool available, string reason)
        {
            Surface = surface;
            BackendId = backendId ?? "";
            Available = available;
            Reason = reason ?? "";
        }
    }

    // No provider-specific branch and no automatic fallback between approved
    // backends. The caller must supply an exact backend ID; discovery alone
    // never authorizes, starts or retries a write.
    public static class WorkspaceExecutionBackendRouting
    {
        public static WorkspaceExecutionRouteDecision Inspect(
            IEnumerable<WorkspaceExecutionBackendDescriptor> backends,
            WorkspaceExecutionSurface requestedSurface, string requestedBackendId)
        {
            if (backends == null) throw new ArgumentNullException(nameof(backends));
            if (!Enum.IsDefined(typeof(WorkspaceExecutionSurface), requestedSurface))
                throw new ArgumentOutOfRangeException(nameof(requestedSurface));
            if (string.IsNullOrWhiteSpace(requestedBackendId))
                return new WorkspaceExecutionRouteDecision(requestedSurface, "", false,
                    "Select a specific backend before requesting execution.");

            var matches = backends.Where(x => x != null &&
                x.BackendId == requestedBackendId).Take(2).ToArray();
            if (matches.Length != 1)
                return new WorkspaceExecutionRouteDecision(requestedSurface,
                    requestedBackendId, false, "Backend is missing or ambiguous.");
            var selected = matches[0];
            if (selected.Surface != requestedSurface)
                return new WorkspaceExecutionRouteDecision(requestedSurface,
                    requestedBackendId, false, "Backend does not support the requested work surface.");
            if (!selected.Available)
                return new WorkspaceExecutionRouteDecision(requestedSurface,
                    requestedBackendId, false, selected.BlockReason);

            // This means only that a verified runtime advertises a matching
            // capability. Separate Task approval and the backend's own
            // permission/sandbox controls are always required to execute.
            return new WorkspaceExecutionRouteDecision(requestedSurface,
                requestedBackendId, true, "Capability advertised; execution requires separate approval.");
        }
    }
}
