using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityAIWorkspace.Core.Agents;

namespace UnityAIWorkspace.Editor
{
    internal sealed class WorkspaceAgentDynamicTool
    {
        internal string Id { get; }
        internal string Description { get; }
        internal string InputSchemaJson { get; }
        internal WorkspaceAgentDynamicTool(string id, string description, string inputSchemaJson)
        {
            Id = id; Description = description; InputSchemaJson = inputSchemaJson;
        }
    }

    internal sealed class WorkspaceAgentToolReply
    {
        internal bool Success;
        internal string Text;
    }

    internal sealed class WorkspaceAgentSessionContext
    {
        internal string ConversationId;
        internal IReadOnlyList<WorkspaceAgentDynamicTool> Tools;
        internal Action<string, string> Bind;
        internal Func<string, string, string, WorkspaceAgentToolReply> Invoke;
    }

    // A native stop request is best effort, not an acknowledgement or rollback guarantee.
    internal interface IWorkspaceAgentTaskControlCapabilities
    {
        bool SupportsNativeStopRequests { get; }
        string TaskControlSummary { get; }
    }

    // Optional adapter contract. Unsupported providers never inherit another adapter's Tool rights.
    internal interface IWorkspaceAgentToolSession
    {
        string IsolationSummary { get; }
        Task<WorkspaceAgentTurnResult> RunToolSessionAsync(WorkspaceAgentTurnRequest request,
            WorkspaceAgentSessionContext context, CancellationToken cancellationToken);
    }
}
