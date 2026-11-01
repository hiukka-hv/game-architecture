using System;
using System.IO;
using System.Linq;
using UnityAIWorkspace.Core.Tasking;
using UnityAIWorkspace.Core.Modules;

namespace UnityAIWorkspace.Editor
{
    // Persists session intent and host progress; Provider dispatch belongs to the runner.
    internal static class WorkspaceTaskSessionService
    {
        internal static WorkspaceTaskSessionStore Store =>
            new WorkspaceTaskSessionStore(WorkspaceStoragePaths.TaskSessionsRoot);

        internal static WorkspaceTaskSessionListing List() =>
            Store.List(WorkspaceProjectIdentity.ProjectId);

        internal static WorkspaceTaskSessionSnapshot Read(string taskId) =>
            Store.Read(WorkspaceProjectIdentity.ProjectId, taskId);

        internal static WorkspaceTaskSessionSnapshot Create(string goal, string moduleId)
        {
            if (string.IsNullOrWhiteSpace(goal) || goal.Trim().Length > 16000)
                throw new ArgumentException("Enter a goal between 1 and 16000 characters.");
            goal = goal.Trim();
            var provider = WorkspaceAgentProviderHost.Active;
            var features = provider as IWorkspaceAgentProviderFeatures;
            var firstLine = goal.Split(new[] { '\r', '\n' },
                StringSplitOptions.RemoveEmptyEntries).First();
            var info = new WorkspaceTaskSessionInfo
            {
                Title = firstLine.Substring(0, Math.Min(160, firstLine.Length)),
                Goal = goal, ProviderId = provider.ProviderId,
                Model = features != null && features.SupportsModelSelection ?
                    WorkspaceTaskDraftSettings.EffectiveModel : "",
                Effort = features != null && features.SupportsEffortSelection ?
                    WorkspaceTaskDraftSettings.EffectiveEffort : ""
            };
            var module = string.IsNullOrEmpty(moduleId) ? null :
                WorkspaceModuleTemplateStore.Find(moduleId) ??
                    throw new InvalidOperationException("Selected Module is unavailable.");
            var method = module == null ? null :
                WorkspaceModuleContextComposer.Prepare(module, null, null).Snapshot;
            return Store.Create(WorkspaceProjectIdentity.ProjectId,
                Guid.NewGuid().ToString("N"), info, null, CaptureSelection(null, moduleId));
        }

        internal static WorkspaceSessionRequestSelection CaptureSelection(
            WorkspaceTaskSessionSnapshot session, string initialModuleId = null)
        {
            var provider = WorkspaceAgentProviderHost.Active;
            var features = provider as IWorkspaceAgentProviderFeatures;
            string model = features != null && features.SupportsModelSelection
                ? WorkspaceTaskDraftSettings.EffectiveModel : "";
            string effort = features != null && features.SupportsEffortSelection
                ? WorkspaceTaskDraftSettings.EffectiveEffort : "";
            WorkspaceAgentModelSelection.Validate(provider, model, effort);
            string workflow = string.IsNullOrEmpty(initialModuleId)
                ? WorkspaceTaskDraftSettings.Workflow : "module";
            WorkspaceModuleDefinition method = null;
            if (workflow == "module")
            {
                string id = initialModuleId ?? WorkspaceTaskDraftSettings.PreferredModuleId;
                var template = WorkspaceModuleTemplateStore.Find(id) ??
                    throw new InvalidOperationException("Selected Workflow is unavailable; reselect it.");
                method = WorkspaceModuleContextComposer.Prepare(template, null, null).Snapshot.Definition;
            }
            else if (workflow == "auto" && session != null)
            {
                // Auto continues the last captured workflow. Model-driven workflow
                // recommendation is a later capability, not silently simulated here.
                var previous = session.Messages.LastOrDefault(x => x.Role == "user" && x.Selection != null);
                method = previous != null ? previous.Selection.Method?.Copy() :
                    session.Invocations.LastOrDefault()?.Definition.Copy();
            }
            var selection = new WorkspaceSessionRequestSelection
            {
                Model = model, Effort = effort,
                InheritModel = !WorkspaceTaskDraftSettings.CustomModel,
                InheritEffort = !WorkspaceTaskDraftSettings.CustomEffort,
                Workflow = workflow, Method = method,
                MethodHash = method == null ? null : new WorkspaceModuleSnapshot(method).ContentHash
            };
            selection.Validate();
            return selection;
        }

        internal static WorkspaceTaskSessionSnapshot AddRequest(WorkspaceTaskSessionSnapshot session,
            string text) => QueueRequest(session, text, "work");

        internal static WorkspaceTaskSessionSnapshot QueueRequest(WorkspaceTaskSessionSnapshot selected,
            string text, string kind, string stopTurnId = null)
        {
            if (selected.ProjectId != WorkspaceProjectIdentity.ProjectId)
                throw new InvalidOperationException("Task belongs to another project.");
            text = (text ?? "").Trim();
            if (text.Length == 0 || text.Length > 16000)
                throw new ArgumentException("Enter a request between 1 and 16000 characters.");
            var session = Read(selected.TaskId);
            if (WorkspaceAgentProviderHost.Active.ProviderId != session.Info.ProviderId)
            {
                throw new InvalidOperationException("Select this Task's Provider before sending a request.");
            }
            return Store.QueueRequest(session.ProjectId, session.TaskId, session.Revision,
                text, kind, stopTurnId, CaptureSelection(session));
        }

        internal static WorkspaceTaskSessionSnapshot WithdrawRequest(string taskId, string messageId)
        {
            var session = Read(taskId);
            return Store.RecordControl(session.ProjectId, taskId, session.Revision, new WorkspaceSessionControl
            {
                Id = Guid.NewGuid().ToString("N"), Kind = "withdraw-request", MessageId = messageId,
                Note = "User withdrew an unconsumed request. Original text is retained as history.",
                Utc = DateTime.UtcNow.ToString("o")
            });
        }

        internal static WorkspaceTaskSessionSnapshot RecordProgress(string taskId)
        {
            var session = Read(taskId);
            var turn = session.Events.LastOrDefault(x => x.Kind == WorkspaceSessionEventKind.TurnRecorded ||
                x.Kind == WorkspaceSessionEventKind.TurnAbandoned)?.Turn;
            var receipts = turn == null ? Array.Empty<WorkspaceSessionToolReceipt>() :
                session.ToolReceipts.Where(x => x.TurnId == turn.Id).ToArray();
            var evidence = receipts.Where(x => x.Disposition == "executed" &&
                WorkspaceSessionToolCatalog.IsObservation(x.ToolId) &&
                x.ContentHash == WorkspaceSessionToolGateway.Hash(x.Content))
                .Select(x => "session-tool:" + x.Id + ":" + x.ContentHash).ToList();
            return Store.AddMessage(session.ProjectId, taskId, session.Revision, new WorkspaceSessionMessage
            {
                Id = Guid.NewGuid().ToString("N"), Role = "system", Utc = DateTime.UtcNow.ToString("o"),
                Text = "Saved host progress at session revision " + session.Revision +
                    ". No Agent turn or Tool was started.\nLatest turn: " +
                    (turn == null ? "none" : turn.State + " · " + turn.Summary) +
                    "\nQueued requests: " + session.PendingMessages.Count +
                    "\nLatest-turn Tool receipts: " + receipts.Length +
                    "; unresolved: " + receipts.Count(x => x.Disposition == "reserved" || x.Disposition == "unknown") +
                    "\nLatest plan: " + (session.Plans.LastOrDefault()?.Revision.ToString() ?? "none") +
                    "\nThis is recorded progress only; it does not establish goal completion or live runtime state.",
                Evidence = evidence
            });
        }

        internal static WorkspaceTaskSessionSnapshot ApplyModule(WorkspaceTaskSessionSnapshot session,
            string moduleId, string goal)
        {
            var template = WorkspaceModuleTemplateStore.Find(moduleId) ??
                throw new InvalidOperationException("Module is unavailable.");
            var method = WorkspaceModuleContextComposer.Prepare(template, null, null).Snapshot;
            return Store.InvokeModule(session.ProjectId, session.TaskId, session.Revision, goal, method);
        }

        internal static string ChangeStamp()
        {
            var path = WorkspaceStoragePaths.TaskSessionsRoot;
            if (!Directory.Exists(path)) return "";
            return string.Join("|", Directory.GetFiles(path, "*.json", SearchOption.TopDirectoryOnly)
                .OrderBy(x => x, StringComparer.Ordinal)
                .Select(x =>
                {
                    var info = new FileInfo(x);
                    return info.Name + ":" + info.Length + ":" + info.LastWriteTimeUtc.Ticks;
                }));
        }
    }
}
