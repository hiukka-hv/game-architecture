using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityAIWorkspace.Core.Agents
{
    // Engine-independent task-turn contract. No provider-specific thread protocol,
    // authentication secrets or tool permissions live in Core.
    public sealed class WorkspaceAgentTurnRequest
    {
        public string TaskId { get; }
        public string ModuleId { get; }
        public string Prompt { get; }
        public string Model { get; }
        public string Effort { get; }

        public WorkspaceAgentTurnRequest(string taskId, string moduleId,
            string prompt, string model, string effort)
        {
            if (string.IsNullOrWhiteSpace(taskId) ||
                string.IsNullOrWhiteSpace(prompt))
                throw new ArgumentException("A task turn requires a task ID and a prompt.");
            TaskId = taskId;
            ModuleId = moduleId ?? "";
            Prompt = prompt;
            Model = model ?? "";
            Effort = effort ?? "";
        }
    }

    public sealed class WorkspaceAgentTurnResult
    {
        public string ProviderId { get; }
        public string TaskId { get; }
        public string ModuleId { get; }
        public string ConversationId { get; }
        public string TurnId { get; }
        public string Status { get; }
        public string Text { get; }
        public string Error { get; }
        public bool OutcomeUnknown { get; }
        public bool Completed => !OutcomeUnknown && Status == "completed" &&
            !string.IsNullOrWhiteSpace(ConversationId) && !string.IsNullOrWhiteSpace(TurnId);

        public WorkspaceAgentTurnResult(string providerId, string taskId,
            string moduleId, string conversationId, string turnId, string status,
            string text, string error, bool outcomeUnknown)
        {
            if (string.IsNullOrWhiteSpace(providerId) || string.IsNullOrWhiteSpace(taskId))
                throw new ArgumentException("Provider/task IDs are required.");
            ProviderId = providerId;
            TaskId = taskId;
            ModuleId = moduleId ?? "";
            ConversationId = conversationId ?? "";
            TurnId = turnId ?? "";
            Status = status ?? "unknown";
            Text = text ?? "";
            Error = error ?? "";
            OutcomeUnknown = outcomeUnknown;
        }
    }

    // Auth/model catalogs and transport are implemented by the provider adapter.
    // Only one host-selected provider may own an active Agent turn at a time.
    public interface IWorkspaceAgentProvider
    {
        string ProviderId { get; }
        string DisplayName { get; }
        bool CanStartTurn { get; }
        string Status { get; }
        Task<WorkspaceAgentTurnResult> RunTurnAsync(
            WorkspaceAgentTurnRequest request, CancellationToken cancellationToken);
    }

    public sealed class WorkspaceAgentProviderRegistry
    {
        private readonly Dictionary<string, IWorkspaceAgentProvider> providers =
            new Dictionary<string, IWorkspaceAgentProvider>(StringComparer.Ordinal);

        public WorkspaceAgentProviderRegistry(IEnumerable<IWorkspaceAgentProvider> items)
        {
            if (items == null) throw new ArgumentNullException(nameof(items));
            foreach (var provider in items)
            {
                if (provider == null || string.IsNullOrWhiteSpace(provider.ProviderId) ||
                    string.IsNullOrWhiteSpace(provider.DisplayName))
                    throw new ArgumentException("Provider ID and name are required.");
                if (providers.ContainsKey(provider.ProviderId))
                    throw new ArgumentException("Duplicate Agent provider ID: " + provider.ProviderId);
                providers.Add(provider.ProviderId, provider);
            }
        }

        public IWorkspaceAgentProvider Resolve(string providerId)
        {
            if (string.IsNullOrWhiteSpace(providerId))
                throw new ArgumentException("Provider ID is required.", nameof(providerId));
            IWorkspaceAgentProvider provider;
            if (!providers.TryGetValue(providerId, out provider))
                throw new InvalidOperationException("Agent provider is not installed: " + providerId);
            return provider;
        }

        public IReadOnlyList<IWorkspaceAgentProvider> Registered =>
            new List<IWorkspaceAgentProvider>(providers.Values).AsReadOnly();
    }
}
