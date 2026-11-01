using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using UnityAIWorkspace.Core.Modules;

namespace UnityAIWorkspace.Core.Tasking
{
    public sealed class WorkspaceTaskSessionListing
    {
        public IReadOnlyList<WorkspaceTaskSessionSnapshot> Sessions { get; internal set; }
        public IReadOnlyList<string> Warnings { get; internal set; }
    }

    // One authoritative journal per continuous Task session.
    // A turn finishing never closes its session. No method here dispatches external work.
    public sealed class WorkspaceTaskSessionStore
    {
        private const int MaxEvents = 20000;
        private const int MaxFileBytes = 16 * 1024 * 1024;
        private readonly string directory;

        public WorkspaceTaskSessionStore(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory))
                throw new ArgumentException("Session directory is required.", nameof(directory));
            this.directory = Path.GetFullPath(directory);
        }

        public WorkspaceTaskSessionSnapshot Create(string projectId, string taskId,
            WorkspaceTaskSessionInfo info, WorkspaceModuleSnapshot method = null,
            WorkspaceSessionRequestSelection selection = null)
        {
            return Locked(projectId, taskId, path =>
            {
                if (File.Exists(path))
                    throw new WorkspaceTaskConflictException("Session ID already exists; open it instead.");
                var journal = new WorkspaceTaskSessionJournal { ProjectId = projectId, TaskId = taskId };
                Append(journal, new WorkspaceTaskSessionEvent
                {
                    Kind = WorkspaceSessionEventKind.Created, Info = Copy(info)
                });
                if (method != null)
                    Append(journal, new WorkspaceTaskSessionEvent
                    {
                        Kind = WorkspaceSessionEventKind.ModuleInvoked,
                        Invocation = new WorkspaceSessionModuleInvocation
                        {
                            Id = Guid.NewGuid().ToString("N"), Goal = info.Goal,
                            Definition = method.Definition, SnapshotHash = method.ContentHash
                        }
                    });
                Append(journal, new WorkspaceTaskSessionEvent
                {
                    Kind = WorkspaceSessionEventKind.MessageAdded,
                    Message = new WorkspaceSessionMessage
                    {
                        Id = Guid.NewGuid().ToString("N"), Role = "user", Text = info.Goal,
                        Selection = selection == null ? null : Copy(selection),
                        Utc = DateTime.UtcNow.ToString("o")
                    }
                });
                var snapshot = Replay(journal);
                Save(path, journal);
                return snapshot;
            });
        }

        public WorkspaceTaskSessionSnapshot Read(string projectId, string taskId)
        {
            var path = FilePath(projectId, taskId);
            if (!File.Exists(path)) return null;
            return Locked(projectId, taskId, p => Replay(Load(p, projectId, taskId)));
        }

        public WorkspaceTaskSessionListing List(string projectId, int limit = 200)
        {
            Id(projectId);
            if (limit < 1 || limit > 1000) throw new ArgumentOutOfRangeException(nameof(limit));
            var sessions = new List<WorkspaceTaskSessionSnapshot>();
            var warnings = new List<string>();
            if (Directory.Exists(directory))
            {
                var files = Directory.GetFiles(directory, "*.json", SearchOption.TopDirectoryOnly)
                    .OrderByDescending(File.GetLastWriteTimeUtc).ToArray();
                foreach (var path in files.Take(limit))
                {
                    try
                    {
                        var journal = Deserialize<WorkspaceTaskSessionJournal>(ReadBytes(path));
                        if (journal == null) throw new InvalidDataException("Missing session.");
                        if (journal.ProjectId != projectId) continue;
                        if (!string.Equals(path, FilePath(projectId, journal.TaskId),
                            StringComparison.Ordinal))
                            throw new InvalidDataException("Session filename does not match its identity.");
                        sessions.Add(Replay(journal));
                    }
                    catch (Exception ex) when (ex is IOException || ex is SerializationException ||
                        ex is ArgumentException || ex is InvalidOperationException)
                    {
                        warnings.Add("Cannot read session " + Path.GetFileName(path) +
                            ": " + ex.GetType().Name + ". Original preserved.");
                    }
                }
                if (files.Length > limit)
                    warnings.Add("Showing the newest " + limit + " session files.");
            }
            return new WorkspaceTaskSessionListing
            {
                Sessions = sessions.OrderByDescending(x => x.UpdatedUtc, StringComparer.Ordinal).ToArray(),
                Warnings = warnings.AsReadOnly()
            };
        }

        public WorkspaceTaskSessionSnapshot AddUserMessage(string projectId, string taskId,
            long expectedRevision, string text) =>
            QueueRequest(projectId, taskId, expectedRevision, text, null);

        public WorkspaceTaskSessionSnapshot QueueRequest(string projectId, string taskId,
            long expectedRevision, string text, string requestKind, string stopTurnId = null,
            WorkspaceSessionRequestSelection selection = null)
        {
            return Locked(projectId, taskId, path =>
            {
                var journal = Load(path, projectId, taskId);
                if (expectedRevision != journal.Events.Count)
                    throw new WorkspaceTaskConflictException("Session changed before queuing this request.");
                var snapshot = Replay(journal);
                if (!string.IsNullOrEmpty(stopTurnId) &&
                    !snapshot.Turns.Any(x => x.Id == stopTurnId && x.State == WorkspaceSessionTurnState.Running))
                    throw new InvalidOperationException("The turn is no longer active; queue without requesting stop.");
                var message = new WorkspaceSessionMessage
                {
                    Id = Guid.NewGuid().ToString("N"), Role = "user", Text = text,
                    RequestKind = requestKind, Selection = selection == null ? null : Copy(selection),
                    Utc = DateTime.UtcNow.ToString("o")
                };
                Append(journal, new WorkspaceTaskSessionEvent
                { Kind = WorkspaceSessionEventKind.MessageAdded, Message = message });
                if (!string.IsNullOrEmpty(stopTurnId) && !snapshot.StopRequested(stopTurnId))
                    Append(journal, new WorkspaceTaskSessionEvent
                    {
                        Kind = WorkspaceSessionEventKind.ControlRecorded,
                        Control = new WorkspaceSessionControl
                        {
                            Id = Guid.NewGuid().ToString("N"), Kind = "stop-requested",
                            TurnId = stopTurnId, MessageId = message.Id, Utc = DateTime.UtcNow.ToString("o"),
                            Note = "User queued a scope change and requested stop. New host Tool dispatch is paused."
                        }
                    });
                snapshot = Replay(journal);
                Save(path, journal);
                return snapshot;
            });
        }

        public WorkspaceTaskSessionSnapshot RecordControl(string projectId, string taskId,
            long expectedRevision, WorkspaceSessionControl control) =>
            Edit(projectId, taskId, expectedRevision, new WorkspaceTaskSessionEvent
            { Kind = WorkspaceSessionEventKind.ControlRecorded, Control = Copy(control) });

        public WorkspaceTaskSessionSnapshot AddMessage(string projectId, string taskId,
            long expectedRevision, WorkspaceSessionMessage message) =>
            Edit(projectId, taskId, expectedRevision, new WorkspaceTaskSessionEvent
            { Kind = WorkspaceSessionEventKind.MessageAdded, Message = Copy(message) });

        public WorkspaceTaskSessionSnapshot RecordTurn(string projectId, string taskId,
            long expectedRevision, WorkspaceSessionTurn turn) =>
            Edit(projectId, taskId, expectedRevision, new WorkspaceTaskSessionEvent
            { Kind = WorkspaceSessionEventKind.TurnRecorded, Turn = Copy(turn) });

        public WorkspaceTaskSessionSnapshot RevisePlan(string projectId, string taskId,
            long expectedRevision, WorkspaceSessionPlan plan) =>
            Edit(projectId, taskId, expectedRevision, new WorkspaceTaskSessionEvent
            { Kind = WorkspaceSessionEventKind.PlanRevised, Plan = Copy(plan) });

        public WorkspaceTaskSessionSnapshot RecordWorkItem(string projectId, string taskId,
            long expectedRevision, WorkspaceSessionWorkItem item) =>
            Edit(projectId, taskId, expectedRevision, new WorkspaceTaskSessionEvent
            { Kind = WorkspaceSessionEventKind.WorkItemRecorded, WorkItem = Copy(item) });

        public WorkspaceTaskSessionSnapshot InvokeModule(string projectId, string taskId,
            long expectedRevision, string goal, WorkspaceModuleSnapshot method)
        {
            if (method == null) throw new ArgumentNullException(nameof(method));
            return Edit(projectId, taskId, expectedRevision, new WorkspaceTaskSessionEvent
            {
                Kind = WorkspaceSessionEventKind.ModuleInvoked,
                Invocation = new WorkspaceSessionModuleInvocation
                {
                    Id = Guid.NewGuid().ToString("N"), Goal = goal,
                    Definition = method.Definition, SnapshotHash = method.ContentHash
                }
            });
        }

        public WorkspaceTaskSessionSnapshot CaptureSkill(string projectId, string taskId,
            long expectedRevision, WorkspaceSessionSkillSnapshot skill) =>
            Edit(projectId, taskId, expectedRevision, new WorkspaceTaskSessionEvent
            { Kind = WorkspaceSessionEventKind.SkillCaptured, Skill = Copy(skill) });

        public WorkspaceTaskSessionSnapshot Checkpoint(string projectId, string taskId,
            long expectedRevision, WorkspaceSessionCheckpoint checkpoint) =>
            Edit(projectId, taskId, expectedRevision, new WorkspaceTaskSessionEvent
            { Kind = WorkspaceSessionEventKind.CheckpointRecorded, Checkpoint = Copy(checkpoint) });

        public WorkspaceTaskSessionSnapshot Rename(string projectId, string taskId,
            long expectedRevision, string title) =>
            Edit(projectId, taskId, expectedRevision, new WorkspaceTaskSessionEvent
            { Kind = WorkspaceSessionEventKind.Renamed, Text = title });

        public WorkspaceTaskSessionSnapshot SetArchived(string projectId, string taskId,
            long expectedRevision, bool archived) =>
            Edit(projectId, taskId, expectedRevision, new WorkspaceTaskSessionEvent
            { Kind = WorkspaceSessionEventKind.ArchiveChanged, Archived = archived });

        public WorkspaceTaskSessionSnapshot RecordApproval(string projectId, string taskId,
            long expectedRevision, WorkspaceSessionApproval approval)
        {
            if (approval == null) throw new ArgumentNullException(nameof(approval));
            // This legacy API is used by the read-only Agent review runner.
            // It must never turn a mutation preview into authority to edit Assets.
            // A future dedicated, human-approved transaction endpoint will need
            // its own atomic validation and reservation path.
            if (approval.MutationScope != null && approval.Decision == "granted")
                throw new InvalidOperationException(
                    "Mutation grants require a dedicated trusted commit approval endpoint.");
            return Edit(projectId, taskId, expectedRevision, new WorkspaceTaskSessionEvent
            { Kind = WorkspaceSessionEventKind.ApprovalRecorded, Approval = Copy(approval) });
        }

        // Atomically records user approval, a running read-only Agent turn,
        // and its WorkItem. This is journal-only: it neither dispatches an
        // Agent nor grants project mutation permissions.
        internal WorkspaceTaskSessionSnapshot ApproveAndStartReadOnlyTurn(
            string projectId, string taskId, long expectedRevision,
            string approvalId, string providerId, string workItemId)
        {
            return Locked(projectId, taskId, path =>
            {
                var journal = Load(path, projectId, taskId);
                if (expectedRevision != journal.Events.Count)
                    throw new WorkspaceTaskConflictException(
                        "Task changed since the read-only plan was reviewed.");
                var session = Replay(journal);
                var pending = session.Approvals.SingleOrDefault(x => x.Id == approvalId);
                if (session.Archived || session.RequiresReview ||
                    session.HasUnresolvedMutations || session.HasRunningTurn ||
                    pending == null || pending.Decision != "pending" ||
                    pending.MutationScope != null ||
                    pending.ContextRevision + 1 != expectedRevision ||
                    pending.PlanRevision != session.Plans.Last().Revision ||
                    session.Info.ProviderId != providerId ||
                    session.Approvals.Any(x => x.Id != approvalId && x.Decision == "pending") ||
                    session.Turns.Any(x => x.Id == pending.TurnId))
                    throw new InvalidOperationException(
                        "Read-only approval or Task context is no longer current.");
                if (!DateTime.TryParse(pending.ExpiresUtc,
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.RoundtripKind, out var expiry) ||
                    expiry.ToUniversalTime() <= DateTime.UtcNow)
                    throw new InvalidOperationException(
                        "Read-only approval expired. Decline and review again.");

                var plan = session.Plans.Last();
                var work = session.WorkItems.SingleOrDefault(x => x.Id == workItemId);
                if (work == null || work.State != WorkspaceSessionWorkState.Planned ||
                    plan.WorkItemIds.Count == 0 ||
                    plan.WorkItemIds[plan.WorkItemIds.Count - 1] != workItemId ||
                    pending.InputMessageIds.Count != session.PendingMessages.Count ||
                    pending.InputMessageIds.Any(x =>
                        !session.PendingMessages.Any(m => m.Id == x)))
                    throw new InvalidOperationException(
                        "Reviewed requests or WorkItem changed before dispatch.");

                var granted = Copy(pending);
                granted.Decision = "granted";
                granted.Reason = "User approved read-only response/observation. " +
                    "No project file or Unity mutation permissions granted.";
                var running = new WorkspaceSessionTurn
                {
                    Id = pending.TurnId, ProviderId = providerId,
                    State = WorkspaceSessionTurnState.Running,
                    Summary = "Read-only Agent turn reserved before Provider dispatch.",
                    InputMessageIds = new List<string>(pending.InputMessageIds)
                };
                var inProgress = Copy(work);
                inProgress.State = WorkspaceSessionWorkState.InProgress;
                inProgress.Summary =
                    "Read-only Agent turn reserved; waiting for Provider response.";

                Append(journal, new WorkspaceTaskSessionEvent
                { Kind = WorkspaceSessionEventKind.ApprovalRecorded, Approval = granted });
                Append(journal, new WorkspaceTaskSessionEvent
                { Kind = WorkspaceSessionEventKind.TurnRecorded, Turn = running });
                Append(journal, new WorkspaceTaskSessionEvent
                { Kind = WorkspaceSessionEventKind.WorkItemRecorded, WorkItem = inProgress });
                var result = Replay(journal);
                Save(path, journal);
                return result;
            });
        }

        // Journal-only preparation. A separate mutation proposal is either
        // fully present (queued request, work, plan, pending approval), or
        // absent. No Agent Tool and no Unity asset writer is invoked here.
        internal WorkspaceTaskSessionSnapshot PrepareMutationReview(
            string projectId, string taskId, long expectedRevision,
            WorkspaceSessionMessage request, WorkspaceSessionWorkItem item,
            WorkspaceSessionPlan plan, WorkspaceSessionApproval approval)
        {
            if (request == null || item == null || plan == null || approval == null)
                throw new ArgumentNullException(
                    "An exact request, work item, plan and review are required.");
            return Locked(projectId, taskId, path =>
            {
                var journal = Load(path, projectId, taskId);
                if (expectedRevision != journal.Events.Count)
                    throw new WorkspaceTaskConflictException(
                        "Task changed during mutation review preparation.");
                var current = Replay(journal);
                if (current.Archived || current.RequiresReview ||
                    current.HasRunningTurn || current.HasUnresolvedMutations ||
                    current.PendingMessages.Count != 0 ||
                    current.Approvals.Any(x => x.Decision == "pending"))
                    throw new InvalidOperationException(
                        "Another Task request or review must be resolved first.");

                if (request.Role != "user" || request.RequestKind != "work" ||
                    !string.IsNullOrEmpty(request.TurnId) ||
                    plan.Revision != current.Plans.Count + 1 ||
                    item.State != WorkspaceSessionWorkState.Planned ||
                    plan.WorkItemIds == null || plan.WorkItemIds.Count != 1 ||
                    plan.WorkItemIds[0] != item.Id ||
                    approval.Decision != "pending" ||
                    approval.MutationScope == null ||
                    approval.PlanRevision != plan.Revision ||
                    approval.ContextRevision != expectedRevision + 3 ||
                    approval.InputMessageIds == null ||
                    approval.InputMessageIds.Count != 1 ||
                    approval.InputMessageIds[0] != request.Id ||
                    approval.MutationScope.ActionCount != 1 ||
                    approval.ToolIds == null || approval.ToolIds.Count != 1 ||
                    approval.ToolIds[0] != approval.MutationScope.Actions[0].ToolId)
                    throw new InvalidOperationException(
                        "Pending mutation review differs from its exact queued request.");

                approval.MutationScope.VerifiedPlan(projectId, taskId, approval);
                Append(journal, new WorkspaceTaskSessionEvent
                {
                    Kind = WorkspaceSessionEventKind.MessageAdded,
                    Message = Copy(request)
                });
                Append(journal, new WorkspaceTaskSessionEvent
                {
                    Kind = WorkspaceSessionEventKind.WorkItemRecorded,
                    WorkItem = Copy(item)
                });
                Append(journal, new WorkspaceTaskSessionEvent
                {
                    Kind = WorkspaceSessionEventKind.PlanRevised,
                    Plan = Copy(plan)
                });
                Append(journal, new WorkspaceTaskSessionEvent
                {
                    Kind = WorkspaceSessionEventKind.ApprovalRecorded,
                    Approval = Copy(approval)
                });
                var result = Replay(journal);
                Save(path, journal);
                return result;
            });
        }

        // Future human-reviewed Native transaction entry point. This records
        // Grant, Running Turn, and the *first* write-ahead reservation atomically.
        // No external Agent, UI or generic Task approval API invokes it.
        // The trusted Editor coordinator must check the registered adapter,
        // project identity, source/.meta and prepared backup before calling.
        internal WorkspaceTaskSessionSnapshot ApproveAndReserveMutation(
            string projectId, string taskId, long expectedRevision,
            string approvalId, string previewHash,
            WorkspaceSessionMutationReceipt reservation)
        {
            if (reservation == null)
                throw new ArgumentNullException(nameof(reservation));
            return Locked(projectId, taskId, path =>
            {
                var journal = Load(path, projectId, taskId);
                if (expectedRevision != journal.Events.Count)
                    throw new WorkspaceTaskConflictException(
                        "Task changed after the mutation was reviewed.");
                var session = Replay(journal);
                if (session.Archived || session.RequiresReview ||
                    session.HasUnresolvedMutations || session.HasRunningTurn ||
                    session.MutationReceipts.Any(x => x.TurnId == reservation.TurnId))
                    throw new InvalidOperationException(
                        "An unfinished Task or mutation outcome needs reconciliation.");

                var pending = session.Approvals.SingleOrDefault(x => x.Id == approvalId);
                if (pending == null || pending.Decision != "pending" ||
                    pending.MutationScope == null ||
                    pending.ContextRevision + 1 != expectedRevision ||
                    pending.PlanRevision != session.Plans.Last().Revision ||
                    pending.MutationScope.PreviewHash != previewHash)
                    throw new InvalidOperationException(
                        "Mutation approval or exact preview is no longer current.");
                if (!DateTime.TryParse(pending.ExpiresUtc,
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.RoundtripKind, out var expiry) ||
                    expiry.ToUniversalTime() <= DateTime.UtcNow)
                    throw new InvalidOperationException("Mutation approval expired.");

                var plan = pending.MutationScope.VerifiedPlan(projectId, taskId, pending);
                if (plan.Actions.Count != 1 || pending.ToolIds.Count != 1 ||
                    pending.ToolIds[0] != plan.Actions[0].ToolId ||
                    session.PendingMessages.Count != pending.InputMessageIds.Count ||
                    !session.PendingMessages.All(x => pending.InputMessageIds.Contains(x.Id)) ||
                    session.Turns.Any(x => x.Id == pending.TurnId) ||
                    session.Approvals.Any(x => x.Id != approvalId && x.Decision == "pending") ||
                    reservation.Status != "reserved" ||
                    reservation.TurnId != pending.TurnId ||
                    reservation.ApprovalId != pending.Id ||
                    reservation.PreviewHash != plan.PreviewHash ||
                    !pending.MutationScope.Actions.Single().MatchesReceipt(reservation))
                    throw new InvalidOperationException(
                        "Write-ahead reservation or Task inputs differ from the reviewed action.");

                var approval = Copy(pending);
                approval.Decision = "granted";
                approval.Reason = "Human-reviewed exact native mutation preview; " +
                    "write-ahead reservation recorded with running Turn.";
                Append(journal, new WorkspaceTaskSessionEvent
                {
                    Kind = WorkspaceSessionEventKind.ApprovalRecorded,
                    Approval = approval
                });
                Append(journal, new WorkspaceTaskSessionEvent
                {
                    Kind = WorkspaceSessionEventKind.TurnRecorded,
                    Turn = new WorkspaceSessionTurn
                    {
                        Id = approval.TurnId,
                        ProviderId = "workspace.native.transaction",
                        State = WorkspaceSessionTurnState.Running,
                        InputMessageIds = new List<string>(approval.InputMessageIds),
                        Summary = "Native transaction reserved in durable journal. " +
                            "Do not replay after interruption."
                    }
                });
                Append(journal, new WorkspaceTaskSessionEvent
                {
                    Kind = WorkspaceSessionEventKind.MutationRecorded,
                    MutationReceipt = Copy(reservation)
                });

                // Replay and single save are under one file lock: no valid
                // persisted state exists with only approval or Turn started.
                var snapshot = Replay(journal);
                Save(path, journal);
                return snapshot;
            });
        }

        public WorkspaceTaskSessionSnapshot RecordTool(string projectId, string taskId,
            long expectedRevision, WorkspaceSessionToolReceipt receipt) =>
            Edit(projectId, taskId, expectedRevision, new WorkspaceTaskSessionEvent
            { Kind = WorkspaceSessionEventKind.ToolRecorded, ToolReceipt = Copy(receipt) });

        // Journal only. Does not execute a mutation; authorization must already
        // exist, and Replay rejects an invalid scope or a forged transition.
        public WorkspaceTaskSessionSnapshot RecordMutation(string projectId, string taskId,
            long expectedRevision, WorkspaceSessionMutationReceipt receipt) =>
            Edit(projectId, taskId, expectedRevision, new WorkspaceTaskSessionEvent
            { Kind = WorkspaceSessionEventKind.MutationRecorded, MutationReceipt = Copy(receipt) });

        // A human acknowledgement does not verify a write. Persist the
        // receipt close-out and the abandoned transaction Turn together so
        // the Task is not left permanently Running after manual inspection.
        // The only supported recovery direction is unknown -> acknowledged.
        internal WorkspaceTaskSessionSnapshot AcknowledgeAndCloseMutation(
            string projectId, string taskId, long expectedRevision,
            WorkspaceSessionMutationReceipt acknowledgement,
            WorkspaceSessionTurn abandoned,
            WorkspaceSessionWorkItem blockedWork,
            WorkspaceSessionCheckpoint checkpoint)
        {
            if (acknowledgement == null || abandoned == null ||
                blockedWork == null || checkpoint == null)
                throw new ArgumentNullException(
                    "Receipt, Turn, WorkItem and checkpoint are required.");
            return Locked(projectId, taskId, path =>
            {
                var journal = Load(path, projectId, taskId);
                if (expectedRevision != journal.Events.Count)
                    throw new WorkspaceTaskConflictException(
                        "Task changed during manual mutation review.");
                var snapshot = Replay(journal);
                var previous = snapshot.MutationReceipts.SingleOrDefault(x =>
                    x.Id == acknowledgement.Id);
                var turn = snapshot.Turns.SingleOrDefault(x =>
                    x.Id == acknowledgement.TurnId);
                var work = snapshot.WorkItems.SingleOrDefault(x =>
                    x.Id == blockedWork.Id);
                if (snapshot.Archived || previous == null ||
                    previous.Status != "unknown" ||
                    acknowledgement.Status != "acknowledged" ||
                    !previous.SameIdentity(acknowledgement) ||
                    snapshot.MutationReceipts.Any(x => x.Id != acknowledgement.Id &&
                        x.NeedsReconciliation) ||
                    turn == null || turn.Id != abandoned.Id ||
                    work == null || blockedWork.State != WorkspaceSessionWorkState.Blocked ||
                    blockedWork.InvocationId != work.InvocationId ||
                    !snapshot.Plans.Any(x => x.WorkItemIds.Contains(blockedWork.Id)) ||
                    (turn.State != WorkspaceSessionTurnState.Running &&
                     turn.State != WorkspaceSessionTurnState.Interrupted &&
                     turn.State != WorkspaceSessionTurnState.OutcomeUnknown &&
                     turn.State != WorkspaceSessionTurnState.Abandoned) ||
                    abandoned.State != WorkspaceSessionTurnState.Abandoned ||
                    abandoned.ProviderId != turn.ProviderId ||
                    !abandoned.InputMessageIds.SequenceEqual(turn.InputMessageIds))
                    throw new InvalidOperationException(
                        "Manual recovery cannot change approval or unrelated Task state.");

                Append(journal, new WorkspaceTaskSessionEvent
                {
                    Kind = WorkspaceSessionEventKind.MutationRecorded,
                    MutationReceipt = Copy(acknowledgement)
                });
                if (turn.State != WorkspaceSessionTurnState.Abandoned)
                    Append(journal, new WorkspaceTaskSessionEvent
                    {
                        Kind = WorkspaceSessionEventKind.TurnAbandoned,
                        Turn = Copy(abandoned)
                    });
                Append(journal, new WorkspaceTaskSessionEvent
                {
                    Kind = WorkspaceSessionEventKind.WorkItemRecorded,
                    WorkItem = Copy(blockedWork)
                });
                Append(journal, new WorkspaceTaskSessionEvent
                {
                    Kind = WorkspaceSessionEventKind.CheckpointRecorded,
                    Checkpoint = Copy(checkpoint)
                });
                var result = Replay(journal);
                Save(path, journal);
                return result;
            });
        }

        public WorkspaceTaskSessionSnapshot AbandonTurn(string projectId, string taskId,
            long expectedRevision, WorkspaceSessionTurn turn) =>
            Edit(projectId, taskId, expectedRevision, new WorkspaceTaskSessionEvent
            { Kind = WorkspaceSessionEventKind.TurnAbandoned, Turn = Copy(turn) });

        public WorkspaceTaskSessionSnapshot FinishTurn(string projectId, string taskId,
            long expectedRevision, WorkspaceSessionTurn turn, WorkspaceSessionMessage message,
            WorkspaceSessionWorkItem work, WorkspaceSessionCheckpoint checkpoint, bool abandonTracking = false)
        {
            return Locked(projectId, taskId, path =>
            {
                var journal = Load(path, projectId, taskId);
                if (expectedRevision != journal.Events.Count)
                    throw new WorkspaceTaskConflictException("Session changed before final receipt.");
                Append(journal, new WorkspaceTaskSessionEvent
                { Kind = abandonTracking ? WorkspaceSessionEventKind.TurnAbandoned :
                    WorkspaceSessionEventKind.TurnRecorded, Turn = Copy(turn) });
                if (message != null)
                    Append(journal, new WorkspaceTaskSessionEvent
                    { Kind = WorkspaceSessionEventKind.MessageAdded, Message = Copy(message) });
                Append(journal, new WorkspaceTaskSessionEvent
                { Kind = WorkspaceSessionEventKind.WorkItemRecorded, WorkItem = Copy(work) });
                Append(journal, new WorkspaceTaskSessionEvent
                { Kind = WorkspaceSessionEventKind.CheckpointRecorded, Checkpoint = Copy(checkpoint) });
                var snapshot = Replay(journal);
                Save(path, journal);
                return snapshot;
            });
        }

        private WorkspaceTaskSessionSnapshot Edit(string projectId, string taskId,
            long expectedRevision, WorkspaceTaskSessionEvent entry)
        {
            return Locked(projectId, taskId, path =>
            {
                var journal = Load(path, projectId, taskId);
                if (expectedRevision != journal.Events.Count)
                    throw new WorkspaceTaskConflictException("Session changed. Refresh before saving.");
                Append(journal, entry);
                var snapshot = Replay(journal);
                Save(path, journal);
                return snapshot;
            });
        }

        private static WorkspaceTaskSessionSnapshot Replay(WorkspaceTaskSessionJournal journal)
        {
            if (journal == null || journal.SchemaVersion != 1 || journal.Events == null ||
                journal.Events.Count == 0 || journal.Events.Count > MaxEvents)
                throw new InvalidDataException("Invalid session journal schema or event count.");
            Id(journal.ProjectId);
            Id(journal.TaskId);
            var messages = new List<WorkspaceSessionMessage>();
            var turns = new Dictionary<string, WorkspaceSessionTurn>(StringComparer.Ordinal);
            var plans = new List<WorkspaceSessionPlan>();
            var work = new Dictionary<string, WorkspaceSessionWorkItem>(StringComparer.Ordinal);
            var invocations = new List<WorkspaceSessionModuleInvocation>();
            var skills = new List<WorkspaceSessionSkillSnapshot>();
            var checkpoints = new List<WorkspaceSessionCheckpoint>();
            var controls = new List<WorkspaceSessionControl>();
            var withdrawn = new HashSet<string>(StringComparer.Ordinal);
            var approvals = new Dictionary<string, WorkspaceSessionApproval>(StringComparer.Ordinal);
            var receipts = new Dictionary<string, WorkspaceSessionToolReceipt>(StringComparer.Ordinal);
            var mutations = new Dictionary<string, WorkspaceSessionMutationReceipt>(StringComparer.Ordinal);
            var eventIds = new HashSet<string>(StringComparer.Ordinal);
            WorkspaceTaskSessionInfo info = null;
            var archived = false;
            var previous = "";
            foreach (var e in journal.Events)
            {
                if (e == null || e.Revision != eventIds.Count + 1 || !eventIds.Add(e.EventId) ||
                    string.IsNullOrWhiteSpace(e.EventId) || e.PreviousHash != previous ||
                    e.Hash != EventHash(journal, e))
                    throw new InvalidDataException("Session event chain is invalid.");
                Utc(e.Utc);
                var payloadCount = new object[]
                {
                    e.Info, e.Message, e.Turn, e.Plan, e.WorkItem, e.Invocation, e.Skill, e.Checkpoint,
                    e.Approval, e.ToolReceipt, e.Control, e.MutationReceipt
                }.Count(x => x != null);
                var scalar = e.Kind == WorkspaceSessionEventKind.Renamed ||
                    e.Kind == WorkspaceSessionEventKind.ArchiveChanged;
                if (payloadCount != (scalar ? 0 : 1))
                    throw new InvalidDataException("Unexpected session event payload.");
                if (info == null && e.Kind != WorkspaceSessionEventKind.Created)
                    throw new InvalidDataException("Session creation must be first.");
                if (archived && e.Kind != WorkspaceSessionEventKind.ArchiveChanged &&
                    e.Kind != WorkspaceSessionEventKind.Renamed)
                    throw new InvalidDataException("Archived sessions are read-only.");
                switch (e.Kind)
                {
                    case WorkspaceSessionEventKind.Created:
                        if (info != null || e.Info == null)
                            throw new InvalidDataException("Duplicate or missing session creation.");
                        Required(e.Info.Title, 160); Required(e.Info.Goal, 16000);
                        Text(e.Info.ProviderId, 128); Text(e.Info.Model, 256); Text(e.Info.Effort, 128);
                        info = Copy(e.Info);
                        break;
                    case WorkspaceSessionEventKind.MessageAdded:
                        var m = e.Message ?? throw new InvalidDataException("Missing message.");
                        Id(m.Id); Required(m.Text, 32000); Utc(m.Utc); References(m.Evidence);
                        if (m.Selection != null)
                        {
                            if (m.Role != "user")
                            {
                                throw new InvalidDataException("Only user requests carry execution selections.");
                            }
                            m.Selection.Validate();
                        }
                        if ((!string.IsNullOrEmpty(m.RequestKind) &&
                             (m.Role != "user" || (m.RequestKind != "work" &&
                              m.RequestKind != "question" && m.RequestKind != "scope-change"))) ||
                            messages.Any(x => x.Id == m.Id) ||
                            (m.Role != "user" && m.Role != "assistant" && m.Role != "system"))
                            throw new InvalidDataException("Invalid or duplicate message.");
                        if (m.Role == "assistant")
                        {
                            WorkspaceSessionTurn owner;
                            if (string.IsNullOrEmpty(m.TurnId) || !turns.TryGetValue(m.TurnId, out owner) ||
                                owner.State != WorkspaceSessionTurnState.Completed)
                                throw new InvalidDataException("Assistant response requires a completed turn.");
                        }
                        else if (!string.IsNullOrEmpty(m.TurnId))
                            throw new InvalidDataException("Only assistant responses bind a turn.");
                        messages.Add(m);
                        break;
                    case WorkspaceSessionEventKind.TurnRecorded:
                    case WorkspaceSessionEventKind.TurnAbandoned:
                        var t = e.Turn ?? throw new InvalidDataException("Missing turn.");
                        Id(t.Id); Id(t.ProviderId); Text(t.ConversationId, 256);
                        Text(t.ProviderTurnId, 256); Text(t.Summary, 16000);
                        References(t.InputMessageIds);
                        if (!Enum.IsDefined(typeof(WorkspaceSessionTurnState), t.State) ||
                            t.InputMessageIds.Count == 0 || t.InputMessageIds.Distinct().Count() != t.InputMessageIds.Count ||
                            t.InputMessageIds.Any(id => !messages.Any(x => x.Id == id && x.Role == "user")))
                            throw new InvalidDataException("Turn input or state is invalid.");
                        WorkspaceSessionTurn prior;
                        if (!turns.TryGetValue(t.Id, out prior))
                        {
                            if (e.Kind != WorkspaceSessionEventKind.TurnRecorded ||
                                t.State != WorkspaceSessionTurnState.Running ||
                                turns.Values.Any(x => x.State == WorkspaceSessionTurnState.Running ||
                                    x.State == WorkspaceSessionTurnState.OutcomeUnknown ||
                                    x.State == WorkspaceSessionTurnState.Interrupted) ||
                                turns.Values.SelectMany(x => x.InputMessageIds).Intersect(t.InputMessageIds).Any() ||
                                t.InputMessageIds.Any(withdrawn.Contains))
                                throw new InvalidDataException("Turn cannot start before prior work is reconciled.");
                        }
                        else if ((e.Kind == WorkspaceSessionEventKind.TurnAbandoned ?
                            (t.State != WorkspaceSessionTurnState.Abandoned ||
                             (prior.State != WorkspaceSessionTurnState.Running &&
                              prior.State != WorkspaceSessionTurnState.OutcomeUnknown &&
                              prior.State != WorkspaceSessionTurnState.Interrupted) ||
                             string.IsNullOrWhiteSpace(t.Summary)) :
                            (prior.State != WorkspaceSessionTurnState.Running ||
                             t.State == WorkspaceSessionTurnState.Abandoned)) ||
                            t.ProviderId != prior.ProviderId ||
                            !t.InputMessageIds.SequenceEqual(prior.InputMessageIds) ||
                            (!string.IsNullOrEmpty(prior.ConversationId) && t.ConversationId != prior.ConversationId) ||
                            (!string.IsNullOrEmpty(prior.ProviderTurnId) && t.ProviderTurnId != prior.ProviderTurnId))
                            throw new InvalidDataException("Turn identity changed or outcome is already final.");
                        if (t.State == WorkspaceSessionTurnState.Completed &&
                            mutations.Values.Any(x => x.TurnId == t.Id &&
                                x.NeedsReconciliation))
                            throw new InvalidDataException(
                                "Cannot complete a Task turn with an unsettled project mutation.");
                        if (t.State == WorkspaceSessionTurnState.Completed &&
                            (string.IsNullOrWhiteSpace(t.ConversationId) || string.IsNullOrWhiteSpace(t.ProviderTurnId)))
                            throw new InvalidDataException("Completed turn requires provider correlation.");
                        turns[t.Id] = t;
                        break;
                    case WorkspaceSessionEventKind.ControlRecorded:
                        var control = e.Control ?? throw new InvalidDataException("Missing Task control.");
                        Id(control.Id); Utc(control.Utc); Required(control.Note, 4000);
                        if (controls.Any(x => x.Id == control.Id))
                            throw new InvalidDataException("Duplicate Task control.");
                        if (control.Kind == "stop-requested")
                        {
                            WorkspaceSessionTurn activeTurn;
                            if (!turns.TryGetValue(control.TurnId ?? "", out activeTurn) ||
                                activeTurn.State != WorkspaceSessionTurnState.Running ||
                                controls.Any(x => x.Kind == control.Kind && x.TurnId == control.TurnId) ||
                                (!string.IsNullOrEmpty(control.MessageId) &&
                                 !messages.Any(x => x.Id == control.MessageId &&
                                     x.Role == "user" && x.RequestKind == "scope-change")))
                                throw new InvalidDataException("Stop request must target an active turn.");
                        }
                        else if (control.Kind == "withdraw-request")
                        {
                            if (!string.IsNullOrEmpty(control.TurnId) ||
                                !messages.Any(x => x.Id == control.MessageId && x.Role == "user") ||
                                turns.Values.SelectMany(x => x.InputMessageIds).Contains(control.MessageId) ||
                                !withdrawn.Add(control.MessageId))
                                throw new InvalidDataException("Only an unconsumed queued request can be withdrawn.");
                        }
                        else throw new InvalidDataException("Unknown Task control.");
                        controls.Add(control);
                        break;
                    case WorkspaceSessionEventKind.ApprovalRecorded:
                        var approval = e.Approval ?? throw new InvalidDataException("Missing approval.");
                        Id(approval.Id); Id(approval.TurnId); Utc(approval.ExpiresUtc);
                        References(approval.ToolIds); References(approval.InputMessageIds);
                        Required(approval.Reason, 8000);
                        // Legacy read-only approvals omit this optional field.
                        // Review exactly the action manifest, not just a claimed hash.
                        var mutationPlan = approval.MutationScope == null ? null :
                            approval.MutationScope.VerifiedPlan(
                                journal.ProjectId, journal.TaskId, approval);
                        if (mutationPlan != null &&
                            mutationPlan.Actions.Any(x => !approval.ToolIds.Contains(x.ToolId)))
                            throw new InvalidDataException(
                                "Mutation approval must explicitly contain each action Tool ID.");
                        if (approval.PlanRevision < 1 || approval.PlanRevision > plans.Count ||
                            approval.InputMessageIds.Count == 0 ||
                            approval.InputMessageIds.Distinct().Count() != approval.InputMessageIds.Count ||
                            approval.ToolIds.Distinct().Count() != approval.ToolIds.Count ||
                            approval.InputMessageIds.Any(id => !messages.Any(m => m.Id == id && m.Role == "user")) ||
                            (approval.Decision != "pending" && approval.Decision != "granted" && approval.Decision != "denied"))
                            throw new InvalidDataException("Approval scope is invalid.");
                        WorkspaceSessionApproval issued;
                        if (!approvals.TryGetValue(approval.Id, out issued))
                        {
                            if (approval.Decision != "pending" || approval.ContextRevision != e.Revision - 1)
                                throw new InvalidDataException("Approval must begin as a scoped pending review.");
                        }
                        else if (issued.Decision != "pending" || approval.Decision == "pending" ||
                            approval.TurnId != issued.TurnId || approval.PlanRevision != issued.PlanRevision ||
                            approval.ContextRevision != issued.ContextRevision ||
                            approval.ExpiresUtc != issued.ExpiresUtc ||
                            !approval.ToolIds.SequenceEqual(issued.ToolIds) ||
                            !approval.InputMessageIds.SequenceEqual(issued.InputMessageIds) ||
                            ((issued.MutationScope == null) != (approval.MutationScope == null)) ||
                            (issued.MutationScope != null &&
                                !issued.MutationScope.SameScope(approval.MutationScope)) ||
                            (approval.Decision == "granted" && e.Revision != issued.ContextRevision + 2))
                            throw new InvalidDataException("Approval changed scope or review is stale.");
                        approvals[approval.Id] = approval;
                        break;
                    case WorkspaceSessionEventKind.ToolRecorded:
                        var receipt = e.ToolReceipt ?? throw new InvalidDataException("Missing Tool receipt.");
                        Id(receipt.Id); Id(receipt.TurnId); Id(receipt.ToolId); Id(receipt.CallId);
                        Required(receipt.ArgumentsJson, 12000); Text(receipt.Content, 32000);
                        Text(receipt.SourceRevision, 256); Id(receipt.ApprovalId);
                        WorkspaceSessionTurn toolTurn;
                        WorkspaceSessionApproval grant;
                        if (!turns.TryGetValue(receipt.TurnId, out toolTurn) ||
                            toolTurn.State != WorkspaceSessionTurnState.Running ||
                            !approvals.TryGetValue(receipt.ApprovalId, out grant) ||
                            grant.Decision != "granted" || grant.TurnId != receipt.TurnId ||
                            !grant.ToolIds.Contains(receipt.ToolId) ||
                            (receipt.Disposition != "reserved" && receipt.Disposition != "executed" &&
                             receipt.Disposition != "blocked" && receipt.Disposition != "unknown"))
                            throw new InvalidDataException("Tool receipt has no active authorized scope.");
                        WorkspaceSessionToolReceipt reserved;
                        if (!receipts.TryGetValue(receipt.Id, out reserved))
                        {
                            if (receipt.Disposition != "reserved" ||
                                controls.Any(x => x.Kind == "stop-requested" && x.TurnId == receipt.TurnId))
                                throw new InvalidDataException("Tool intent requires an active scope without a stop request.");
                        }
                        else if (reserved.Disposition != "reserved" || receipt.Disposition == "reserved" ||
                            receipt.TurnId != reserved.TurnId || receipt.ToolId != reserved.ToolId ||
                            receipt.ArgumentsJson != reserved.ArgumentsJson ||
                            receipt.CallId != reserved.CallId || receipt.ApprovalId != reserved.ApprovalId)
                            throw new InvalidDataException("Tool receipt identity changed or is already final.");
                        if (receipt.Disposition == "executed" &&
                            (string.IsNullOrEmpty(receipt.Content) || Hash(receipt.Content) != receipt.ContentHash ||
                             string.IsNullOrEmpty(receipt.SourceRevision)))
                            throw new InvalidDataException("Tool result lacks source provenance or a valid content hash.");
                        receipts[receipt.Id] = receipt;
                        break;
                    case WorkspaceSessionEventKind.MutationRecorded:
                        var mutation = e.MutationReceipt ??
                            throw new InvalidDataException("Missing mutation receipt.");
                        Id(mutation.Id); Id(mutation.TurnId); Id(mutation.ApprovalId);
                        Id(mutation.ActionId); Id(mutation.ToolId); Id(mutation.AdapterId);
                        Id(mutation.Operation); Utc(mutation.Utc);
                        Text(mutation.Detail, 4000);
                        Text(mutation.BackupReference, 1024);
                        Text(mutation.EvidenceReference, 1024);
                        if (!LowerHex(mutation.PreviewHash, 64) ||
                            !LowerHex(mutation.ProposedChangeHash, 64) ||
                            !OptionalHex(mutation.ExpectedGuid, 32) ||
                            !OptionalHex(mutation.ExpectedContentHash, 64) ||
                            !OptionalHex(mutation.ResultGuid, 32) ||
                            !OptionalHex(mutation.ResultContentHash, 64))
                            throw new InvalidDataException("Mutation SHA-256 or GUID format is invalid.");
                        var mutationSource = UnityAIWorkspace.Core.Permissions.WorkspaceExecutionGrant
                            .CanonicalAssetPath(mutation.SourcePath, true);
                        if (!string.IsNullOrEmpty(mutation.DestinationPath))
                            UnityAIWorkspace.Core.Permissions.WorkspaceExecutionGrant
                                .CanonicalAssetPath(mutation.DestinationPath, true);
                        if (mutationSource.StartsWith("Assets/UnityAIWorkspace/", StringComparison.Ordinal))
                            throw new InvalidDataException("Workspace source cannot be a mutation target.");
                        WorkspaceSessionTurn mutationTurn;
                        WorkspaceSessionApproval mutationApproval;
                        // After a domain reload, a previously reserved write
                        // may have a Turn marked Interrupted/OutcomeUnknown.
                        // Allow ONLY the safe downward "unknown" transition,
                        // never a fresh reservation or a success assertion.
                        if (!turns.TryGetValue(mutation.TurnId, out mutationTurn) ||
                            (mutationTurn.State != WorkspaceSessionTurnState.Running &&
                             !((mutation.Status == "unknown" ||
                                mutation.Status == "acknowledged") &&
                               (mutationTurn.State == WorkspaceSessionTurnState.Interrupted ||
                                mutationTurn.State == WorkspaceSessionTurnState.OutcomeUnknown ||
                                mutationTurn.State == WorkspaceSessionTurnState.Abandoned))) ||
                            !approvals.TryGetValue(mutation.ApprovalId, out mutationApproval) ||
                            mutationApproval.Decision != "granted" ||
                            mutationApproval.TurnId != mutation.TurnId ||
                            mutationApproval.MutationScope == null ||
                            mutationApproval.MutationScope.PreviewHash != mutation.PreviewHash ||
                            mutationApproval.MutationScope.AdapterId != mutation.AdapterId ||
                            !mutationApproval.MutationScope.Actions.Any(x => x.MatchesReceipt(mutation)) ||
                            !mutationApproval.ToolIds.Contains(mutation.ToolId) ||
                            !mutation.TargetsWithin(mutationApproval.MutationScope))
                            throw new InvalidDataException("Mutation receipt is outside the journaled approval.");
                        WorkspaceSessionMutationReceipt previousMutation;
                        if (!mutations.TryGetValue(mutation.Id, out previousMutation))
                        {
                            if (mutation.Status != "reserved" ||
                                DateTime.Parse(e.Utc, System.Globalization.CultureInfo.InvariantCulture,
                                    System.Globalization.DateTimeStyles.RoundtripKind).ToUniversalTime() >
                                DateTime.Parse(mutationApproval.ExpiresUtc,
                                    System.Globalization.CultureInfo.InvariantCulture,
                                    System.Globalization.DateTimeStyles.RoundtripKind).ToUniversalTime() ||
                                mutations.Values.Count(x => x.TurnId == mutation.TurnId) >=
                                    mutationApproval.MutationScope.ActionCount ||
                                mutations.Values.Any(x => x.TurnId == mutation.TurnId &&
                                    x.ActionId == mutation.ActionId) ||
                                controls.Any(x => x.Kind == "stop-requested" &&
                                    x.TurnId == mutation.TurnId))
                                throw new InvalidDataException("Mutation must be reserved once while active.");
                        }
                        else
                        {
                            if (!mutation.SameIdentity(previousMutation) ||
                                !((previousMutation.Status == "reserved" &&
                                    (mutation.Status == "applied" ||
                                     mutation.Status == "blocked" ||
                                     mutation.Status == "unknown")) ||
                                  (previousMutation.Status == "applied" &&
                                    (mutation.Status == "verified" ||
                                     mutation.Status == "unknown")) ||
                                  (previousMutation.Status == "unknown" &&
                                    mutation.Status == "acknowledged")))
                                throw new InvalidDataException("Mutation transition is invalid or replayed.");
                        }
                        if (mutation.Status == "acknowledged")
                        {
                            if (string.IsNullOrWhiteSpace(mutation.Detail) ||
                                mutation.Detail.Length < 40 ||
                                string.IsNullOrWhiteSpace(mutation.EvidenceReference) ||
                                !mutation.EvidenceReference.StartsWith("manual-review:", StringComparison.Ordinal) ||
                                !LowerHex(mutation.EvidenceReference.Substring("manual-review:".Length), 64))
                                throw new InvalidDataException(
                                    "Manual close-out requires durable readback evidence and a user review note.");
                            // Never accept a claim that an unknown mutation was verified.
                            if (!string.IsNullOrEmpty(mutation.ResultGuid) ||
                                !string.IsNullOrEmpty(mutation.ResultContentHash))
                                throw new InvalidDataException(
                                    "Manual close-out is not a verified output receipt.");
                        }
                        if (mutation.Status == "verified")
                        {
                            if (string.IsNullOrWhiteSpace(mutation.EvidenceReference) ||
                                string.IsNullOrWhiteSpace(mutation.Detail) ||
                                string.IsNullOrWhiteSpace(mutation.ResultGuid))
                                throw new InvalidDataException(
                                    "Verified mutations require persisted GUID and evidence.");
                            switch (mutation.Operation)
                            {
                                case "file.create":
                                case "file.edit":
                                    if (mutation.ResultContentHash != mutation.ProposedChangeHash ||
                                        (mutation.Operation == "file.edit" &&
                                         mutation.ResultGuid != mutation.ExpectedGuid))
                                        throw new InvalidDataException(
                                            "Verified file content or original GUID differs from approved preview.");
                                    break;
                                case "asset.move":
                                    if (mutation.ResultGuid != mutation.ExpectedGuid)
                                        throw new InvalidDataException(
                                            "Verified asset move did not preserve the approved GUID.");
                                    break;
                                case "file.delete":
                                case "asset.delete":
                                    throw new InvalidDataException(
                                        "Deletion requires a dedicated verified absence receipt contract.");
                                default:
                                    throw new InvalidDataException(
                                        "Unknown operation cannot be marked verified.");
                            }
                        }
                        mutations[mutation.Id] = mutation;
                        break;
                    case WorkspaceSessionEventKind.WorkItemRecorded:
                        var w = e.WorkItem ?? throw new InvalidDataException("Missing work item.");
                        Id(w.Id); Required(w.Title, 500); Text(w.Summary, 8000); References(w.Evidence);
                        if (!Enum.IsDefined(typeof(WorkspaceSessionWorkState), w.State) ||
                            (!string.IsNullOrEmpty(w.InvocationId) && !invocations.Any(x => x.Id == w.InvocationId)) ||
                            (w.State == WorkspaceSessionWorkState.Verified && w.Evidence.Count == 0))
                            throw new InvalidDataException("Work item needs valid scope and verification evidence.");
                        WorkspaceSessionWorkItem oldWork;
                        if (work.TryGetValue(w.Id, out oldWork) && oldWork.InvocationId != w.InvocationId)
                            throw new InvalidDataException("Work item invocation cannot change.");
                        work[w.Id] = w;
                        break;
                    case WorkspaceSessionEventKind.PlanRevised:
                        var plan = e.Plan ?? throw new InvalidDataException("Missing plan.");
                        Required(plan.Description, 32000); Required(plan.ChangeReason, 4000);
                        References(plan.WorkItemIds);
                        if (plan.Revision != plans.Count + 1 ||
                            plan.WorkItemIds.Distinct().Count() != plan.WorkItemIds.Count ||
                            plan.WorkItemIds.Any(id => !work.ContainsKey(id)))
                            throw new InvalidDataException("Plan revision or work references are invalid.");
                        plans.Add(plan);
                        break;
                    case WorkspaceSessionEventKind.ModuleInvoked:
                        var invocation = e.Invocation ?? throw new InvalidDataException("Missing invocation.");
                        Id(invocation.Id); Required(invocation.Goal, 16000);
                        if (invocations.Any(x => x.Id == invocation.Id) ||
                            new WorkspaceModuleSnapshot(invocation.Definition).ContentHash != invocation.SnapshotHash)
                            throw new InvalidDataException("Module invocation snapshot is invalid.");
                        invocations.Add(invocation);
                        break;
                    case WorkspaceSessionEventKind.SkillCaptured:
                        var skill = e.Skill ?? throw new InvalidDataException("Missing Skill snapshot.");
                        Id(skill.Id); Id(skill.SkillId); Required(skill.Content, 65536);
                        Text(skill.Version, 256); Text(skill.SourceReference, 2048);
                        if (!string.IsNullOrEmpty(skill.SelectionKey) &&
                            (skill.SelectionKey.Length != 71 ||
                             !skill.SelectionKey.StartsWith("skills:", StringComparison.Ordinal) ||
                             skill.SelectionKey.Substring(7).Any(c =>
                                 !((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f')))))
                            throw new InvalidDataException("Invalid Skill selection identity.");
                        if (skills.Any(x => x.Id == skill.Id) || Hash(skill.Content) != skill.ContentHash ||
                            (!string.IsNullOrEmpty(skill.InvocationId) &&
                                !invocations.Any(x => x.Id == skill.InvocationId)))
                            throw new InvalidDataException("Skill snapshot hash or scope is invalid.");
                        skills.Add(skill);
                        break;
                    case WorkspaceSessionEventKind.CheckpointRecorded:
                        var checkpoint = e.Checkpoint ?? throw new InvalidDataException("Missing checkpoint.");
                        Id(checkpoint.Id); Required(checkpoint.Summary, 16000);
                        References(checkpoint.References);
                        if (checkpoints.Any(x => x.Id == checkpoint.Id))
                            throw new InvalidDataException("Duplicate checkpoint.");
                        checkpoints.Add(checkpoint);
                        break;
                    case WorkspaceSessionEventKind.Renamed:
                        Required(e.Text, 160); info.Title = e.Text;
                        break;
                    case WorkspaceSessionEventKind.ArchiveChanged:
                        if (turns.Values.Any(x => x.State == WorkspaceSessionTurnState.Running))
                            throw new InvalidDataException("Cannot archive while an Agent turn is running.");
                        archived = e.Archived;
                        break;
                    default:
                        throw new InvalidDataException("Unknown session event.");
                }
                previous = e.Hash;
            }
            return new WorkspaceTaskSessionSnapshot
            {
                ProjectId = journal.ProjectId, TaskId = journal.TaskId, Info = info,
                Revision = journal.Events.Count, UpdatedUtc = journal.Events.Last().Utc, Archived = archived,
                Events = journal.Events.AsReadOnly(), Messages = messages.AsReadOnly(),
                Turns = turns.Values.ToArray(), Plans = plans.AsReadOnly(),
                WorkItems = work.Values.ToArray(), Invocations = invocations.AsReadOnly(),
                Skills = skills.AsReadOnly(), Checkpoints = checkpoints.AsReadOnly(),
                Approvals = approvals.Values.ToArray(), ToolReceipts = receipts.Values.ToArray(),
                MutationReceipts = mutations.Values.ToArray(),
                Controls = controls.AsReadOnly()
            };
        }

        private static void Append(WorkspaceTaskSessionJournal journal, WorkspaceTaskSessionEvent e)
        {
            if (journal.Events.Count >= MaxEvents) throw new InvalidOperationException("Session event budget reached.");
            e.Revision = journal.Events.Count + 1;
            e.EventId = Guid.NewGuid().ToString("N");
            e.Utc = DateTime.UtcNow.ToString("o");
            e.PreviousHash = journal.Events.Count == 0 ? "" : journal.Events.Last().Hash;
            e.Hash = EventHash(journal, e);
            journal.Events.Add(e);
        }

        private T Locked<T>(string projectId, string taskId, Func<string, T> operation)
        {
            var path = FilePath(projectId, taskId);
            Directory.CreateDirectory(directory);
            using (new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                return operation(path);
        }

        private string FilePath(string projectId, string taskId)
        {
            Id(projectId); Id(taskId);
            return Path.Combine(directory, Hash(projectId + "\n" + taskId) + ".json");
        }

        private static WorkspaceTaskSessionJournal Load(string path, string projectId, string taskId)
        {
            var journal = Deserialize<WorkspaceTaskSessionJournal>(ReadBytes(path));
            if (journal == null || journal.ProjectId != projectId || journal.TaskId != taskId)
                throw new InvalidDataException("Session identity mismatch.");
            Replay(journal);
            return journal;
        }

        private static byte[] ReadBytes(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (stream.Length <= 0 || stream.Length > MaxFileBytes)
                    throw new InvalidDataException("Session file size is invalid.");
                using (var memory = new MemoryStream())
                { stream.CopyTo(memory); return memory.ToArray(); }
            }
        }

        private static void Save(string path, WorkspaceTaskSessionJournal journal)
        {
            var bytes = Serialize(journal);
            if (bytes.Length > MaxFileBytes) throw new InvalidOperationException("Session file budget reached.");
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temp, bytes);
                if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        private static byte[] Serialize<T>(T value)
        {
            using (var stream = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(T)).WriteObject(stream, value);
                return stream.ToArray();
            }
        }

        private static T Deserialize<T>(byte[] bytes)
        {
            using (var stream = new MemoryStream(bytes))
                return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(stream);
        }

        private static T Copy<T>(T value)
        {
            if (value == null) throw new ArgumentNullException(nameof(value));
            return Deserialize<T>(Serialize(value));
        }

        private static string EventHash(WorkspaceTaskSessionJournal journal, WorkspaceTaskSessionEvent e)
        {
            var previous = e.Hash;
            try
            {
                e.Hash = "";
                return Hash(journal.ProjectId + "\n" + journal.TaskId + "\n" +
                    Encoding.UTF8.GetString(Serialize(e)));
            }
            finally { e.Hash = previous; }
        }

        private static string Hash(string text)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text)))
                    .Replace("-", "").ToLowerInvariant();
        }

        private static bool LowerHex(string value, int length) =>
            value != null && value.Length == length &&
            value.All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'));

        private static bool OptionalHex(string value, int length) =>
            string.IsNullOrEmpty(value) || LowerHex(value, length);

        private static void Id(string value)
        {
            Required(value, 256);
            if (value.Any(char.IsWhiteSpace) || value.Any(char.IsControl))
                throw new ArgumentException("Invalid identifier.");
        }

        private static void Required(string value, int max)
        {
            if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("Required value is missing.");
            Text(value, max);
        }

        private static void Text(string value, int max)
        {
            if (value != null && (value.Length > max ||
                value.Any(c => char.IsControl(c) && c != '\n' && c != '\r' && c != '\t')))
                throw new ArgumentException("Value exceeds the allowed size or characters.");
        }

        private static void References(List<string> values)
        {
            if (values == null || values.Count > 100) throw new ArgumentException("Invalid reference list.");
            foreach (var value in values) Required(value, 2048);
        }

        private static void Utc(string value)
        {
            DateTime utc;
            if (!DateTime.TryParse(value, CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out utc) || utc.Kind != DateTimeKind.Utc)
                throw new InvalidDataException("A UTC timestamp is required.");
        }
    }
}
