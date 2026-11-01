using System;

namespace UnityAIWorkspace.Editor
{
    // Codex item kinds are NOT interchangeable. Input/response/reasoning are
    // passive protocol messages; all actual tool/activity kinds must fail closed.
    internal static class WorkspaceCodexPlanningItemPolicy
    {
        internal static bool IsPassive(string type)
        {
            switch (type)
            {
                case "userMessage":
                case "agentMessage":
                case "reasoning":
                case "plan":
                case "contextCompaction":
                    return true;
                default:
                    return false;
            }
        }

        internal static bool IsResponseText(string type)
        {
            return type == "agentMessage" || type == "plan";
        }

        // Only stable known kind identifiers may be printed to Console.
        // Never print item payloads, commands, arguments or arbitrary strings.
        internal static string SafeKind(string type)
        {
            switch (type)
            {
                case "userMessage":
                case "agentMessage":
                case "reasoning":
                case "plan":
                case "contextCompaction":
                case "commandExecution":
                case "fileChange":
                case "mcpToolCall":
                case "dynamicToolCall":
                case "collabToolCall":
                case "webSearch":
                case "imageView":
                case "functionCallOutput":
                case "enteredReviewMode":
                case "exitedReviewMode":
                    return type;
                default:
                    return "unknown-or-unsupported";
            }
        }
    }
}
