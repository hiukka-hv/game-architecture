using System;
using System.IO;
using System.Linq;
using UnityAIWorkspace.Core.Agents;
using UnityAIWorkspace.Core.Capabilities;

namespace UnityAIWorkspace.Editor
{
    // Read-only diagnostic, never an execution gate or write permission.
    // Runtime permissions still require independent verification and approval.
    internal static class WorkspaceAgentExecutionReadiness
    {
        internal static string Describe(IWorkspaceAgentProvider provider)
        {
            if (provider == null) throw new ArgumentNullException(nameof(provider));

            var connection = WorkspaceAgentConnectionStatus.From(provider);
            var hasTaskTools = provider is IWorkspaceAgentToolSession;
            var availableMutations = WorkspaceSessionToolCatalog.Registry.All.Count(x =>
                x.Available && x.Risk == WorkspaceToolRisk.ProjectMutation);

            var status = "Connection: " + connection.Label +
                "\nTask turns: " + (provider is IWorkspaceAgentProviderFeatures features &&
                    features.SupportsTaskTurns ? "advertised" : "not advertised") +
                "\nWorkspace observation Tools: " + (hasTaskTools ? "supported" : "not supported") +
                "\nRegistered project-mutation Tools: " + availableMutations +
                "\nProject file execution: NOT READY. Connected does not imply permission.";

            if (provider.ProviderId == WorkspaceCodexAgentProvider.Id)
            {
                var actual = Path.GetFullPath(WorkspaceCodexPlanningHost.WorkingDirectory)
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                var project = Path.GetFullPath(WorkspaceStoragePaths.ProjectRoot)
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                var isProject = string.Equals(actual, project,
                    Path.DirectorySeparatorChar == '\\' ?
                        StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
                return status +
                    "\nCodex: isolated Planning Host; sandbox read-only; native shell/file tools disabled." +
                    "\nWorking directory: " +
                    (isProject ? "Unity project root" : "separate ReadOnlyWork directory") +
                    "\nNext: a separately authorized project-scoped Agent execution integration. " +
                    "Do not alter the existing read-only Chat Host.";
            }

            if (provider.ProviderId == WorkspaceClaudeCliAgentProvider.Id)
                return status +
                    "\nClaude: restricted single-turn CLI; Edit/Write/Bash and MCP tools disabled." +
                    "\nNext: a provider-scoped execution integration with explicit permissions.";

            if (provider.ProviderId == WorkspaceExternalMcpAgentProvider.Id)
                return status +
                    "\nExternal MCP: client presence is not evidence of native file-edit permission." +
                    "\nNext: verify the selected executor's supported operations and scope.";

            return status +
                "\nThis Provider has no registered, verified project-file execution capability.";
        }
    }
}
