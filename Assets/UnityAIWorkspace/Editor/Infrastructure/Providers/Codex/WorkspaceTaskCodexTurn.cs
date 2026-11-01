using System;
using System.Text;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace UnityAIWorkspace.Editor
{
    // One Codex app-server turn belongs to one Workspace task, not the legacy Test chat.
    internal sealed class WorkspaceTaskCodexResult
    {
        internal string TaskId;
        internal string ModuleId;
        internal string ThreadId;
        internal string TurnId;
        internal string Status;
        internal string Text;
        internal string Error;
        internal bool OutcomeUnknown;
        internal bool Completed =>
            !OutcomeUnknown && Status == "completed" &&
            !string.IsNullOrWhiteSpace(ThreadId) && !string.IsNullOrWhiteSpace(TurnId);
    }

    internal sealed class WorkspaceTaskCodexTurn
    {
        private readonly StringBuilder text = new StringBuilder();
        internal readonly string TaskId;
        internal readonly string ModuleId;
        internal readonly TaskCompletionSource<WorkspaceTaskCodexResult> Completion =
            new TaskCompletionSource<WorkspaceTaskCodexResult>(
                TaskCreationOptions.RunContinuationsAsynchronously);
        internal string ThreadId { get; private set; }
        internal string TurnId { get; private set; }
        internal WorkspaceAgentSessionContext SessionContext;
        internal readonly Queue<string> EarlyNotifications = new Queue<string>();
        internal int EarlyNotificationCharacters;
        internal string LastProviderError;
        internal bool CancelRequested;
        internal bool InterruptSent;
        internal bool Finished { get; private set; }
        internal bool SawDelta;
        internal System.Threading.CancellationTokenRegistration CancellationRegistration;

        internal WorkspaceTaskCodexTurn(string taskId, string moduleId)
        {
            if (string.IsNullOrWhiteSpace(taskId))
                throw new ArgumentException("Task ID is required.");
            TaskId = taskId;
            ModuleId = moduleId ?? "";
        }

        internal bool BindThread(string id)
        {
            if (Finished || string.IsNullOrWhiteSpace(id)) return false;
            if (ThreadId != null) return ThreadId == id;
            ThreadId = id;
            return true;
        }

        internal bool BindTurn(string id)
        {
            if (Finished || ThreadId == null || string.IsNullOrWhiteSpace(id)) return false;
            if (TurnId != null) return TurnId == id;
            TurnId = id;
            return true;
        }

        internal bool Matches(string thread, string turn)
        {
            return !Finished && ThreadId != null && TurnId != null &&
                thread == ThreadId && turn == TurnId;
        }

        internal void AppendText(string thread, string turn, string delta)
        {
            if (!Matches(thread, turn) || string.IsNullOrEmpty(delta)) return;
            SawDelta = true;
            if (text.Length < 16384)
                text.Append(delta.Substring(0, Math.Min(delta.Length, 16384 - text.Length)));
        }

        internal void AcceptFinalText(string thread, string turn, string finalText)
        {
            if (!Matches(thread, turn) || SawDelta || string.IsNullOrWhiteSpace(finalText)) return;
            if (text.Length == 0)
                text.Append(finalText.Substring(0, Math.Min(finalText.Length, 16384)));
        }

        internal bool TryFinish(string thread, string turn, string status, string error)
        {
            if (!Matches(thread, turn)) return false;
            Finish(status ?? "unknown", error, false);
            return true;
        }

        internal bool RejectBeforeTurn(string reason)
        {
            if (Finished || TurnId != null) return false;
            Finish("blocked", reason, false);
            return true;
        }

        internal void FailUnknown(string reason)
        {
            if (!Finished) Finish("unknown", reason, true);
        }

        private void Finish(string status, string error, bool outcomeUnknown)
        {
            if (Finished) return;
            Finished = true;
            CancellationRegistration.Dispose();
            Completion.TrySetResult(new WorkspaceTaskCodexResult
            {
                TaskId = TaskId,
                ModuleId = ModuleId,
                ThreadId = ThreadId,
                TurnId = TurnId,
                Status = status,
                Error = error ?? "",
                Text = text.ToString(),
                OutcomeUnknown = outcomeUnknown
            });
        }
    }
}
