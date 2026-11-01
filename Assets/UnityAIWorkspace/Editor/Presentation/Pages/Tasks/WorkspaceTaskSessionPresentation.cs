using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine.UIElements;
using UnityAIWorkspace.Core.Tasking;

namespace UnityAIWorkspace.Editor
{
    internal static class WorkspaceTaskUi
    {
        internal static Label Text(string text, string css = "ua-small")
        {
            var label = WorkspaceTaskDashboard.StyledLabel(text, css);
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.minWidth = 0;
            label.style.flexShrink = 0;
            return label;
        }

        internal static Button Button(string text, Action action, bool primary = false) =>
            WorkspaceTaskDashboard.ActionButton(text, action, primary);

        internal static VisualElement Row()
        {
            var row = new VisualElement();
            row.AddToClassList("ua-session-row");
            return row;
        }

        internal static Foldout Fold(string key, string title, bool initial = false)
        {
            var fold = new Foldout { text = title, value = SessionState.GetBool(key, initial) };
            fold.AddToClassList("ua-session-fold");
            fold.RegisterValueChangedCallback(e => { if (e.target == fold) SessionState.SetBool(key, e.newValue); });
            return fold;
        }

        internal static void Body(VisualElement parent, string key, string title, string text)
        {
            var fold = Fold(key, title);
            var actions = Row();
            actions.Add(Button("Copy", () => EditorGUIUtility.systemCopyBuffer = text ?? ""));
            fold.Add(actions);
            fold.Add(Text(text ?? ""));
            parent.Add(fold);
        }

        internal static VisualElement Card(string title, string state = null)
        {
            var card = WorkspaceTaskDashboard.Card(title);
            card.AddToClassList("ua-session-card");
            if (!string.IsNullOrEmpty(state))
                card.Add(Text(state, "ua-session-meta"));
            return card;
        }

        internal static ScrollView Scroll()
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("ua-session-scroll");
            return scroll;
        }

        internal static string Time(string utc)
        {
            DateTime time;
            return DateTime.TryParse(utc, null, System.Globalization.DateTimeStyles.RoundtripKind, out time) ?
                time.ToLocalTime().ToString("dd/MM HH:mm:ss") : utc ?? "";
        }
    }

    // Projects only durable events; no synthesized Provider stream or verification.
    internal static class WorkspaceTaskTimelineView
    {
        internal static void Draw(VisualElement parent, WorkspaceTaskSessionSnapshot session,
            string key, int visible, Action earlier)
        {
            var turns = new HashSet<string>(StringComparer.Ordinal);
            var receipts = new HashSet<string>(StringComparer.Ordinal);
            var events = new List<WorkspaceTaskSessionEvent>();
            foreach (var item in session.Events)
            {
                if (item.Kind == WorkspaceSessionEventKind.MessageAdded ||
                    item.Kind == WorkspaceSessionEventKind.PlanRevised ||
                    item.Kind == WorkspaceSessionEventKind.ApprovalRecorded ||
                    item.Kind == WorkspaceSessionEventKind.ControlRecorded ||
                    item.Kind == WorkspaceSessionEventKind.ModuleInvoked ||
                    ((item.Kind == WorkspaceSessionEventKind.TurnRecorded ||
                      item.Kind == WorkspaceSessionEventKind.TurnAbandoned) && turns.Add(item.Turn.Id)) ||
                    (item.Kind == WorkspaceSessionEventKind.ToolRecorded && receipts.Add(item.ToolReceipt.Id)) ||
                    (item.Kind == WorkspaceSessionEventKind.CheckpointRecorded &&
                     !item.Checkpoint.References.Any(x => x.StartsWith("project-memory-sha256:", StringComparison.Ordinal))))
                    events.Add(item);
            }
            if (events.Count > visible)
                parent.Add(WorkspaceTaskUi.Button("Show earlier activity (" + (events.Count - visible) + ")", earlier));
            var pending = new HashSet<string>(session.PendingMessages.Select(x => x.Id), StringComparer.Ordinal);
            foreach (var item in events.Skip(Math.Max(0, events.Count - visible)))
            {
                var eventKey = key + "." + item.EventId;
                var when = WorkspaceTaskUi.Time(item.Utc);
                if (item.Message != null)
                {
                    var message = item.Message;
                    var state = pending.Contains(message.Id) ? "Queued " + (message.RequestKind ?? "work") :
                        session.RequestWithdrawn(message.Id) ? "Withdrawn request · retained as history" : message.Role;
                    var card = WorkspaceTaskUi.Card(message.Role == "user" ? "You" :
                        message.Role == "assistant" ? "Agent" : "Workspace", state + " · " + when);
                    card.AddToClassList("ua-session-message-" + message.Role);
                    if (message.Text.Length > 2400)
                        WorkspaceTaskUi.Body(card, eventKey + ".text", "Full message · " + message.Text.Length + " characters", message.Text);
                    else card.Add(WorkspaceTaskUi.Text(message.Text, "ua-result-text"));
                    if (message.Evidence.Count > 0)
                    {
                        var evidence = WorkspaceTaskUi.Fold(eventKey + ".evidence", "Evidence (" + message.Evidence.Count + ")");
                        foreach (var reference in message.Evidence) evidence.Add(WorkspaceTaskUi.Text(reference, "ua-subtle"));
                        card.Add(evidence);
                    }
                    parent.Add(card);
                }
                else if (item.Turn != null)
                {
                    var turn = session.Turns.Single(x => x.Id == item.Turn.Id);
                    var card = WorkspaceTaskUi.Card("Agent turn · " + turn.State, turn.ProviderId + " · started " + when);
                    card.Add(WorkspaceTaskUi.Text(turn.Summary));
                    card.Add(WorkspaceTaskUi.Text(session.ToolReceipts.Count(x => x.TurnId == turn.Id) +
                        " Tool receipt(s). Output is shown when the Provider result is recorded.", "ua-subtle"));
                    WorkspaceTaskUi.Body(card, eventKey + ".ids", "Provider correlation",
                        "Local turn: " + turn.Id + "\nConversation: " + turn.ConversationId + "\nProvider turn: " + turn.ProviderTurnId);
                    parent.Add(card);
                }
                else if (item.ToolReceipt != null)
                {
                    var receipt = session.ToolReceipts.Single(x => x.Id == item.ToolReceipt.Id);
                    var card = WorkspaceTaskUi.Card(receipt.ToolId, receipt.Disposition + " · requested " + when);
                    if (receipt.Disposition == "reserved" || receipt.Disposition == "unknown")
                        card.Add(WorkspaceTaskUi.Text("Outcome requires review. No automatic replay.", "ua-amber"));
                    WorkspaceTaskUi.Body(card, eventKey + ".result", "Tool result", receipt.Content ?? "Waiting for a durable result.");
                    WorkspaceTaskUi.Body(card, eventKey + ".args", "Arguments and receipt",
                        "Call: " + receipt.CallId + "\nReceipt: " + receipt.Id +
                        "\nContent hash: " + receipt.ContentHash + "\nSource revision: " + receipt.SourceRevision +
                        "\nArguments:\n" + receipt.ArgumentsJson);
                    parent.Add(card);
                }
                else if (item.Plan != null)
                {
                    var card = WorkspaceTaskUi.Card("Plan revision " + item.Plan.Revision, when);
                    WorkspaceTaskUi.Body(card, eventKey + ".plan", "Reviewed scope and context", item.Plan.Description);
                    parent.Add(card);
                }
                else if (item.Approval != null)
                {
                    parent.Add(WorkspaceTaskUi.Text("Plan " + item.Approval.PlanRevision + " · " +
                        item.Approval.Decision + " · " + when, "ua-session-event"));
                }
                else if (item.Control != null)
                {
                    var card = WorkspaceTaskUi.Card(item.Control.Kind, when);
                    card.Add(WorkspaceTaskUi.Text(item.Control.Note));
                    parent.Add(card);
                }
                else if (item.Invocation != null)
                {
                    parent.Add(WorkspaceTaskUi.Text("Method added: " + item.Invocation.Definition.Name +
                        " · revision " + item.Invocation.Definition.Revision + " · " + when, "ua-session-event"));
                }
                else if (item.Checkpoint != null)
                {
                    var card = WorkspaceTaskUi.Card("Checkpoint saved", when);
                    card.Add(WorkspaceTaskUi.Text(item.Checkpoint.Summary));
                    WorkspaceTaskUi.Body(card, eventKey + ".refs", "Checkpoint references",
                        string.Join("\n", item.Checkpoint.References));
                    parent.Add(card);
                }
            }
        }
    }

    // Reference-only details. Editing actions are explicit callbacks to the session services.
    internal static class WorkspaceTaskDetailsView
    {
        internal static void Draw(VisualElement parent, WorkspaceTaskSessionSnapshot session,
            string key, Action<string> navigate, Action<Func<WorkspaceTaskSessionSnapshot>> change)
        {
            var plan = session.Plans.LastOrDefault();
            var progress = WorkspaceTaskUi.Fold(key + ".plan", "Plan & progress", true);
            progress.Add(WorkspaceTaskUi.Text(plan == null ? "No reviewed plan yet." : "Latest plan · revision " + plan.Revision));
            foreach (var item in session.WorkItems.Where(x => plan == null || plan.WorkItemIds.Contains(x.Id)))
            {
                var card = WorkspaceTaskUi.Card(item.State.ToString());
                card.Add(WorkspaceTaskUi.Text(item.Title));
                card.Add(WorkspaceTaskUi.Text(item.Summary, "ua-subtle"));
                progress.Add(card);
            }
            if (plan != null) WorkspaceTaskUi.Body(progress, key + ".latestPlan", "Full latest plan", plan.Description);
            var history = WorkspaceTaskUi.Fold(key + ".plans", "Earlier plans (" + Math.Max(0, session.Plans.Count - 1) + ")");
            if (session.Plans.Count > 31) history.Add(WorkspaceTaskUi.Text("Showing the most recent 30 earlier plans.", "ua-subtle"));
            foreach (var earlier in session.Plans.Take(Math.Max(0, session.Plans.Count - 1))
                .Skip(Math.Max(0, session.Plans.Count - 31)))
                WorkspaceTaskUi.Body(history, key + ".plan." + earlier.Revision, "Revision " + earlier.Revision, earlier.Description);
            progress.Add(history);
            parent.Add(progress);

            var methods = WorkspaceTaskUi.Fold(key + ".methods", "Module methods (" + session.Invocations.Count + ")", true);
            if (session.Invocations.Count == 0) methods.Add(WorkspaceTaskUi.Text("General Task · no guiding Module required."));
            for (var i = 0; i < session.Invocations.Count; i++)
            {
                var method = session.Invocations[i];
                var card = WorkspaceTaskUi.Card((i == 0 ? "Guiding: " : "Additional: ") + method.Definition.Name);
                card.Add(WorkspaceTaskUi.Text(method.Definition.Purpose));
                card.Add(WorkspaceTaskUi.Text("Revision " + method.Definition.Revision + " · " + method.Goal, "ua-subtle"));
                WorkspaceTaskUi.Body(card, key + ".method." + method.Id, "Snapshot hash", method.SnapshotHash);
                methods.Add(card);
            }
            parent.Add(methods);

            var memory = plan == null ? null : session.Checkpoints.FirstOrDefault(x =>
                plan.ChangeReason == "Reviewed scope with project-memory-checkpoint=" + x.Id);
            var selectionKey = "";
            if (memory != null)
            {
                const string marker = "\nCURRENT SKILL SELECTION (guidance only): ";
                var offset = memory.Summary.LastIndexOf(marker, StringComparison.Ordinal);
                if (offset >= 0)
                    selectionKey = memory.Summary.Substring(offset + marker.Length).Split('\n')[0].Trim();
            }
            var current = session.Skills.Where(x => !string.IsNullOrEmpty(selectionKey) && x.SelectionKey == selectionKey).ToArray();
            var skills = WorkspaceTaskUi.Fold(key + ".skills", "Skills selected for plan (" + current.Length + ")", true);
            skills.Add(WorkspaceTaskUi.Text("Captured guidance for the latest plan; capture alone does not imply execution.", "ua-subtle"));
            if (current.Length == 0) skills.Add(WorkspaceTaskUi.Text("No Skill sources captured for this reviewed selection.", "ua-subtle"));
            foreach (var skill in current)
            {
                var source = WorkspaceTaskUi.Fold(key + ".skill." + skill.Id, skill.SkillId + " · " + skill.Version);
                source.Add(WorkspaceTaskUi.Text("Hash: " + skill.ContentHash + "\nSource: " + skill.SourceReference, "ua-subtle"));
                WorkspaceTaskUi.Body(source, key + ".source." + skill.Id, "Captured guidance", skill.Content);
                skills.Add(source);
            }
            var oldSkills = session.Skills.Where(x => !current.Any(c => c.Id == x.Id)).ToArray();
            var captures = WorkspaceTaskUi.Fold(key + ".oldSkills", "Historical captures (" + oldSkills.Length + ")");
            if (oldSkills.Length > 30) captures.Add(WorkspaceTaskUi.Text("Showing the most recent 30 historical captures.", "ua-subtle"));
            foreach (var old in oldSkills.Skip(Math.Max(0, oldSkills.Length - 30)))
                WorkspaceTaskUi.Body(captures, key + ".oldSkill." + old.Id,
                    old.SkillId + " · " + old.Version, "Hash: " + old.ContentHash + "\n" + old.Content);
            skills.Add(captures);
            parent.Add(skills);

            var knowledge = WorkspaceTaskUi.Fold(key + ".knowledge", "Reviewed Project Knowledge");
            knowledge.Add(WorkspaceTaskUi.Text("Saved reference context, not a live observation. Related changes require another review.", "ua-subtle"));
            if (memory != null) WorkspaceTaskUi.Body(knowledge, key + ".memory", "Exact context snapshot", memory.Summary);
            else knowledge.Add(WorkspaceTaskUi.Text("No project-memory checkpoint in the latest plan.", "ua-subtle"));
            knowledge.Add(WorkspaceTaskUi.Button("Open Project Knowledge", () => navigate("knowledge")));
            parent.Add(knowledge);

            var verification = WorkspaceTaskUi.Fold(key + ".verification", "Verification & results");
            verification.Add(WorkspaceTaskUi.Text(
                "Answered means the Agent replied without verified project evidence. " +
                "Verified means recorded Editor observation evidence exists; neither proves gameplay or full goal completion.",
                "ua-subtle"));
            foreach (var work in session.WorkItems.Where(x => x.State != WorkspaceSessionWorkState.Planned &&
                x.State != WorkspaceSessionWorkState.InProgress).Reverse().Take(30))
            {
                var result = WorkspaceTaskUi.Fold(key + ".result." + work.Id, work.State + " · " + work.Title);
                result.Add(WorkspaceTaskUi.Text(work.Summary));
                foreach (var reference in work.Evidence) result.Add(WorkspaceTaskUi.Text(reference, "ua-subtle"));
                verification.Add(result);
            }
            parent.Add(verification);
            var changes = WorkspaceTaskUi.Fold(key + ".changes", "Changes / diffs");
            changes.Add(WorkspaceTaskUi.Text("No asset diff is captured by the current execution adapter. " +
                "Registered Task Tools currently observe Editor structure or propose memory.", "ua-subtle"));
            parent.Add(changes);

            var settings = WorkspaceTaskUi.Fold(key + ".session", "Session details");
            var title = new TextField("Title") { value = SessionState.GetString(key + ".title", session.Info.Title) };
            title.RegisterValueChangedCallback(e => SessionState.SetString(key + ".title", e.newValue ?? ""));
            settings.Add(title);
            settings.Add(WorkspaceTaskUi.Button("Rename Task", () => change(() =>
            {
                var latest = WorkspaceTaskSessionService.Read(session.TaskId);
                return WorkspaceTaskSessionService.Store.Rename(latest.ProjectId, latest.TaskId, latest.Revision, title.value);
            })));
            settings.Add(WorkspaceTaskUi.Text("Task: " + session.TaskId + "\nProvider: " + session.Info.ProviderId +
                "\nModel: " + (string.IsNullOrEmpty(session.Info.Model) ? "Provider default" : session.Info.Model) +
                "\nEffort: " + (string.IsNullOrEmpty(session.Info.Effort) ? "Default" : session.Info.Effort) +
                "\nJournal revision: " + session.Revision + "\nUpdated: " + WorkspaceTaskUi.Time(session.UpdatedUtc), "ua-subtle"));
            settings.Add(WorkspaceTaskUi.Text(WorkspaceTaskSessionRunner.ControlSummary(session), "ua-subtle"));
            parent.Add(settings);

            var recovery = WorkspaceTaskUi.Fold(key + ".history", "Controls, checkpoints & receipts");
            recovery.Add(WorkspaceTaskUi.Text("Showing the most recent 30 records per history type. Full records remain saved.", "ua-subtle"));
            foreach (var control in session.Controls.Reverse().Take(30))
                WorkspaceTaskUi.Body(recovery, key + ".control." + control.Id, control.Kind + " · " +
                    WorkspaceTaskUi.Time(control.Utc), control.Note + "\nTurn: " + control.TurnId + "\nRequest: " + control.MessageId);
            foreach (var checkpoint in session.Checkpoints.Reverse().Take(30))
                WorkspaceTaskUi.Body(recovery, key + ".checkpoint." + checkpoint.Id, "Checkpoint " + checkpoint.Id,
                    checkpoint.Summary + "\n" + string.Join("\n", checkpoint.References));
            foreach (var receipt in session.ToolReceipts.Reverse().Take(30))
                WorkspaceTaskUi.Body(recovery, key + ".receipt." + receipt.Id, receipt.ToolId + " · " + receipt.Disposition,
                    "Call: " + receipt.CallId + "\nHash: " + receipt.ContentHash + "\n" + receipt.Content);
            parent.Add(recovery);
        }
    }
}
