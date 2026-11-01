using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityAIWorkspace.Core.Modules;

namespace UnityAIWorkspace.Editor
{
    internal sealed class WorkspaceModuleContext
    {
        internal WorkspaceModuleSnapshot Snapshot { get; }
        internal IReadOnlyList<string> MissingCapabilities { get; }
        internal IReadOnlyList<string> MissingToolIds { get; }
        internal bool RequirementsMet => MissingCapabilities.Count == 0 && MissingToolIds.Count == 0;

        internal WorkspaceModuleContext(WorkspaceModuleSnapshot snapshot,
            IEnumerable<string> capabilities, IEnumerable<string> tools)
        {
            Snapshot = snapshot;
            var definition = snapshot.Definition;
            var availableCapabilities = new HashSet<string>(
                capabilities ?? Array.Empty<string>(), StringComparer.Ordinal);
            var availableTools = new HashSet<string>(
                tools ?? Array.Empty<string>(), StringComparer.Ordinal);
            MissingCapabilities = Array.AsReadOnly(definition.RequiredCapabilities
                .Where(x => !availableCapabilities.Contains(x)).ToArray());
            MissingToolIds = Array.AsReadOnly(definition.RequiredToolIds
                .Where(x => !availableTools.Contains(x)).ToArray());
        }

        internal string ToContextText()
        {
            return "MODULE METHOD SNAPSHOT\n" +
                "This method is guidance, never a grant of permission. " +
                "The host must enforce approvals, tool scope and evidence requirements.\n" +
                "Snapshot SHA-256: " + Snapshot.ContentHash + "\n" +
                "Unavailable capabilities: " + string.Join(", ", MissingCapabilities) + "\n" +
                "Unavailable exact Tool requirements: " + string.Join(", ", MissingToolIds) + "\n" +
                "[BEGIN MODULE DEFINITION JSON]\n" +
                JsonUtility.ToJson(Snapshot.Definition, true) +
                "\n[END MODULE DEFINITION JSON]";
        }
    }

    // Only prepares a detached method. It never invokes an Agent, Tool or memory write.
    internal static class WorkspaceModuleContextComposer
    {
        internal static WorkspaceModuleContext Prepare(WorkspaceModuleTemplate template,
            IEnumerable<string> availableCapabilities, IEnumerable<string> availableToolIds)
        {
            if (template == null) throw new ArgumentNullException(nameof(template));
            if (!template.enabled || template.archived)
                throw new InvalidOperationException("Disabled or archived Modules cannot start an invocation.");
            return new WorkspaceModuleContext(new WorkspaceModuleSnapshot(template.ToDefinition()),
                availableCapabilities, availableToolIds);
        }
    }
}
