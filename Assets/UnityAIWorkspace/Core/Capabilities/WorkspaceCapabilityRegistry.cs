using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityAIWorkspace.Core.Capabilities
{
    // Capability registrations describe authority-independent operations.
    // They do not execute commands or imply a permission grant.
    public sealed class WorkspaceCapabilityRegistration
    {
        public string ToolId { get; }
        public string CapabilityId { get; }
        public string AdapterId { get; }
        public WorkspaceToolRisk Risk { get; }
        public string Description { get; }
        public int Priority { get; }
        public bool Available { get; }

        public WorkspaceCapabilityRegistration(string toolId, string capabilityId,
            string adapterId, WorkspaceToolRisk risk, string description,
            int priority = 100, bool available = true)
        {
            ToolId = Identifier(toolId, nameof(toolId));
            CapabilityId = Identifier(capabilityId, nameof(capabilityId));
            AdapterId = Identifier(adapterId, nameof(adapterId));
            if (!Enum.IsDefined(typeof(WorkspaceToolRisk), risk))
                throw new ArgumentOutOfRangeException(nameof(risk));
            if (string.IsNullOrWhiteSpace(description) || description.Length > 2048)
                throw new ArgumentException("A bounded capability description is required.",
                    nameof(description));
            if (priority < 0 || priority > 10000)
                throw new ArgumentOutOfRangeException(nameof(priority));
            Risk = risk;
            Description = description;
            Priority = priority;
            Available = available;
        }

        private static string Identifier(string value, string argument)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > 128 ||
                value.Any(c => !(char.IsLetterOrDigit(c) || c == '_' ||
                    c == '-' || c == '.')))
                throw new ArgumentException("Invalid capability identifier.", argument);
            return value;
        }
    }

    public interface IWorkspaceCapabilityProvider
    {
        string AdapterId { get; }
        IEnumerable<WorkspaceCapabilityRegistration> Discover();
    }

    // A stable immutable catalog: registered Tool IDs must be globally unique.
    // Multiple adapters may support a capability, but implicit adapter switching
    // during a mutating Task is forbidden; the approved Tool ID stays authoritative.
    public sealed class WorkspaceCapabilityRegistry
    {
        private readonly Dictionary<string, WorkspaceCapabilityRegistration> byTool;
        private readonly WorkspaceCapabilityRegistration[] ordered;

        public WorkspaceCapabilityRegistry(IEnumerable<WorkspaceCapabilityRegistration> registrations)
        {
            if (registrations == null) throw new ArgumentNullException(nameof(registrations));
            ordered = registrations.OrderBy(x => x == null ? "" : x.CapabilityId,
                    StringComparer.Ordinal)
                .ThenBy(x => x == null ? int.MaxValue : x.Priority)
                .ThenBy(x => x == null ? "" : x.AdapterId, StringComparer.Ordinal)
                .ThenBy(x => x == null ? "" : x.ToolId, StringComparer.Ordinal)
                .ToArray();
            if (ordered.Any(x => x == null))
                throw new ArgumentException("Null capability registration.");
            if (ordered.Length > 512)
                throw new ArgumentException("Capability registry exceeds configured budget.");
            byTool = new Dictionary<string, WorkspaceCapabilityRegistration>(StringComparer.Ordinal);
            foreach (var item in ordered)
            {
                if (!byTool.TryAdd(item.ToolId, item))
                    throw new ArgumentException("Duplicate Tool ID: " + item.ToolId);
            }
        }

        public IReadOnlyList<WorkspaceCapabilityRegistration> All =>
            Array.AsReadOnly(ordered);

        public WorkspaceCapabilityRegistration ByTool(string toolId) =>
            toolId != null && byTool.TryGetValue(toolId, out var entry) ? entry : null;

        public IReadOnlyList<WorkspaceCapabilityRegistration> Find(string capabilityId,
            IEnumerable<string> permittedTools = null)
        {
            if (string.IsNullOrWhiteSpace(capabilityId))
                return Array.AsReadOnly(Array.Empty<WorkspaceCapabilityRegistration>());
            var allowed = permittedTools == null ? null :
                new HashSet<string>(permittedTools, StringComparer.Ordinal);
            return Array.AsReadOnly(ordered.Where(x => x.Available &&
                x.CapabilityId == capabilityId &&
                (allowed == null || allowed.Contains(x.ToolId))).ToArray());
        }

        public IReadOnlyList<WorkspaceCapabilityRegistration> AvailableFor(
            IEnumerable<string> permittedTools)
        {
            if (permittedTools == null)
                return Array.AsReadOnly(Array.Empty<WorkspaceCapabilityRegistration>());
            var set = new HashSet<string>(permittedTools, StringComparer.Ordinal);
            return Array.AsReadOnly(ordered.Where(x => x.Available && set.Contains(x.ToolId))
                .ToArray());
        }
    }
}
