using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using UnityAIWorkspace.Core.Modules;

namespace UnityAIWorkspace.Core.Tasking
{
    public sealed class WorkspaceTaskConflictException : InvalidOperationException
    {
        public WorkspaceTaskConflictException(string message) : base(message) { }
    }

    public enum WorkspaceSessionTurnState { Running = 1, Completed, Failed, Cancelled, Interrupted, OutcomeUnknown, Abandoned }
    // Keep existing serialized enum values stable for old Task journals.
    // Answered is a completed Agent response without verified project evidence.
    public enum WorkspaceSessionWorkState
    {
        Planned = 1, InProgress = 2, Blocked = 3, Verified = 4,
        Failed = 5, Cancelled = 6, Answered = 7
    }
    public enum WorkspaceSessionEventKind
    {
        Created = 1, MessageAdded, TurnRecorded, PlanRevised, WorkItemRecorded,
        ModuleInvoked, SkillCaptured, CheckpointRecorded, Renamed, ArchiveChanged,
        ApprovalRecorded, ToolRecorded, TurnAbandoned, ControlRecorded, MutationRecorded
    }

    [DataContract]
    public sealed class WorkspaceTaskSessionInfo
    {
        [DataMember(Order = 1)] public string Title;
        [DataMember(Order = 2)] public string Goal;
        [DataMember(Order = 3)] public string ProviderId;
        [DataMember(Order = 4)] public string Model;
        [DataMember(Order = 5)] public string Effort;
    }

    [DataContract]
    public sealed class WorkspaceSessionMessage
    {
        [DataMember(Order = 1)] public string Id;
        [DataMember(Order = 2)] public string Role;
        [DataMember(Order = 3)] public string Text;
        [DataMember(Order = 4)] public string TurnId;
        [DataMember(Order = 5)] public string Utc;
        [DataMember(Order = 6)] public List<string> Evidence = new List<string>();
        [DataMember(Order = 7, EmitDefaultValue = false)] public string RequestKind;
        [DataMember(Order = 8, EmitDefaultValue = false)] public WorkspaceSessionRequestSelection Selection;
    }

    [DataContract]
    public sealed class WorkspaceSessionTurn
    {
        [DataMember(Order = 1)] public string Id;
        [DataMember(Order = 2)] public string ProviderId;
        [DataMember(Order = 3)] public string ConversationId;
        [DataMember(Order = 4)] public string ProviderTurnId;
        [DataMember(Order = 5)] public WorkspaceSessionTurnState State;
        [DataMember(Order = 6)] public string Summary;
        [DataMember(Order = 7)] public List<string> InputMessageIds = new List<string>();
    }

    [DataContract]
    public sealed class WorkspaceSessionPlan
    {
        [DataMember(Order = 1)] public int Revision;
        [DataMember(Order = 2)] public string Description;
        [DataMember(Order = 3)] public string ChangeReason;
        [DataMember(Order = 4)] public List<string> WorkItemIds = new List<string>();
    }

    [DataContract]
    public sealed class WorkspaceSessionWorkItem
    {
        [DataMember(Order = 1)] public string Id;
        [DataMember(Order = 2)] public string Title;
        [DataMember(Order = 3)] public string InvocationId;
        [DataMember(Order = 4)] public WorkspaceSessionWorkState State;
        [DataMember(Order = 5)] public string Summary;
        [DataMember(Order = 6)] public List<string> Evidence = new List<string>();
    }

    [DataContract]
    public sealed class WorkspaceSessionModuleInvocation
    {
        [DataMember(Order = 1)] public string Id;
        [DataMember(Order = 2)] public string Goal;
        [DataMember(Order = 3)] public WorkspaceModuleDefinition Definition;
        [DataMember(Order = 4)] public string SnapshotHash;
    }

    [DataContract]
    public sealed class WorkspaceSessionSkillSnapshot
    {
        [DataMember(Order = 1)] public string Id;
        [DataMember(Order = 2)] public string SkillId;
        [DataMember(Order = 3)] public string Version;
        [DataMember(Order = 4)] public string ContentHash;
        [DataMember(Order = 5)] public string Content;
        [DataMember(Order = 6)] public string SourceReference;
        [DataMember(Order = 7)] public string InvocationId;
        [DataMember(Order = 8, EmitDefaultValue = false)] public string SelectionKey;
    }

    [DataContract]
    public sealed class WorkspaceSessionCheckpoint
    {
        [DataMember(Order = 1)] public string Id;
        [DataMember(Order = 2)] public string Summary;
        [DataMember(Order = 3)] public List<string> References = new List<string>();
    }

    [DataContract]
    public sealed class WorkspaceSessionApproval
    {
        [DataMember(Order = 1)] public string Id;
        [DataMember(Order = 2)] public string TurnId;
        [DataMember(Order = 3)] public int PlanRevision;
        [DataMember(Order = 4)] public long ContextRevision;
        [DataMember(Order = 5)] public string Decision;
        [DataMember(Order = 6)] public string ExpiresUtc;
        [DataMember(Order = 7)] public List<string> ToolIds = new List<string>();
        [DataMember(Order = 8)] public List<string> InputMessageIds = new List<string>();
        [DataMember(Order = 9)] public string Reason;
        [DataMember(Order = 10, EmitDefaultValue = false)]
        public WorkspaceSessionMutationScope MutationScope;
    }

    [DataContract]
    public sealed class WorkspaceSessionToolReceipt
    {
        [DataMember(Order = 1)] public string Id;
        [DataMember(Order = 2)] public string TurnId;
        [DataMember(Order = 3)] public string ToolId;
        [DataMember(Order = 4)] public string CallId;
        [DataMember(Order = 5)] public string ArgumentsJson;
        [DataMember(Order = 6)] public string Disposition;
        [DataMember(Order = 7)] public string Content;
        [DataMember(Order = 8)] public string ContentHash;
        [DataMember(Order = 9)] public string SourceRevision;
        [DataMember(Order = 10)] public string ApprovalId;
    }

    [DataContract]
    public sealed class WorkspaceSessionControl
    {
        [DataMember(Order = 1)] public string Id;
        [DataMember(Order = 2)] public string Kind;
        [DataMember(Order = 3)] public string TurnId;
        [DataMember(Order = 4)] public string MessageId;
        [DataMember(Order = 5)] public string Note;
        [DataMember(Order = 6)] public string Utc;
    }

    // Journal payloads are detached records, never execution or permission commands.
    [DataContract]
    public sealed class WorkspaceTaskSessionEvent
    {
        [DataMember(Order = 1)] public long Revision;
        [DataMember(Order = 2)] public string EventId;
        [DataMember(Order = 3)] public string Utc;
        [DataMember(Order = 4)] public WorkspaceSessionEventKind Kind;
        [DataMember(Order = 5)] public string Text;
        [DataMember(Order = 6)] public bool Archived;
        [DataMember(Order = 7)] public WorkspaceTaskSessionInfo Info;
        [DataMember(Order = 8)] public WorkspaceSessionMessage Message;
        [DataMember(Order = 9)] public WorkspaceSessionTurn Turn;
        [DataMember(Order = 10)] public WorkspaceSessionPlan Plan;
        [DataMember(Order = 11)] public WorkspaceSessionWorkItem WorkItem;
        [DataMember(Order = 12)] public WorkspaceSessionModuleInvocation Invocation;
        [DataMember(Order = 13)] public WorkspaceSessionSkillSnapshot Skill;
        [DataMember(Order = 14)] public WorkspaceSessionCheckpoint Checkpoint;
        [DataMember(Order = 15)] public string PreviousHash;
        [DataMember(Order = 16)] public string Hash;
        [DataMember(Order = 17, EmitDefaultValue = false)] public WorkspaceSessionApproval Approval;
        [DataMember(Order = 18, EmitDefaultValue = false)] public WorkspaceSessionToolReceipt ToolReceipt;
        [DataMember(Order = 19, EmitDefaultValue = false)] public WorkspaceSessionControl Control;
        [DataMember(Order = 20, EmitDefaultValue = false)] public WorkspaceSessionMutationReceipt MutationReceipt;
    }

    [DataContract]
    internal sealed class WorkspaceTaskSessionJournal
    {
        [DataMember(Order = 1)] public int SchemaVersion = 1;
        [DataMember(Order = 2)] public string ProjectId;
        [DataMember(Order = 3)] public string TaskId;
        [DataMember(Order = 4)] public List<WorkspaceTaskSessionEvent> Events =
            new List<WorkspaceTaskSessionEvent>();
    }

    public sealed class WorkspaceTaskSessionSnapshot
    {
        public string ProjectId { get; internal set; }
        public string TaskId { get; internal set; }
        public long Revision { get; internal set; }
        public string UpdatedUtc { get; internal set; }
        public WorkspaceTaskSessionInfo Info { get; internal set; }
        public bool Archived { get; internal set; }
        public IReadOnlyList<WorkspaceTaskSessionEvent> Events { get; internal set; }
        public IReadOnlyList<WorkspaceSessionMessage> Messages { get; internal set; }
        public IReadOnlyList<WorkspaceSessionTurn> Turns { get; internal set; }
        public IReadOnlyList<WorkspaceSessionPlan> Plans { get; internal set; }
        public IReadOnlyList<WorkspaceSessionWorkItem> WorkItems { get; internal set; }
        public IReadOnlyList<WorkspaceSessionModuleInvocation> Invocations { get; internal set; }
        public IReadOnlyList<WorkspaceSessionSkillSnapshot> Skills { get; internal set; }
        public IReadOnlyList<WorkspaceSessionCheckpoint> Checkpoints { get; internal set; }

        public IReadOnlyList<WorkspaceSessionApproval> Approvals { get; internal set; }
        public IReadOnlyList<WorkspaceSessionToolReceipt> ToolReceipts { get; internal set; }
        public IReadOnlyList<WorkspaceSessionMutationReceipt> MutationReceipts { get; internal set; }

        public bool HasUnresolvedMutations =>
            MutationReceipts != null && MutationReceipts.Any(x => x.NeedsReconciliation);

        public IReadOnlyList<WorkspaceSessionControl> Controls { get; internal set; }

        public bool StopRequested(string turnId) =>
            Controls.Any(x => x.Kind == "stop-requested" && x.TurnId == turnId);

        public bool RequestWithdrawn(string messageId) =>
            Controls.Any(x => x.Kind == "withdraw-request" && x.MessageId == messageId);

        public bool HasRunningTurn => Turns.Any(x => x.State == WorkspaceSessionTurnState.Running);
        public bool RequiresReview => Turns.Any(x =>
            x.State == WorkspaceSessionTurnState.Running ||
            x.State == WorkspaceSessionTurnState.OutcomeUnknown ||
            x.State == WorkspaceSessionTurnState.Interrupted);

        public IReadOnlyList<WorkspaceSessionMessage> PendingMessages
        {
            get
            {
                var consumed = new HashSet<string>(Turns.SelectMany(x => x.InputMessageIds),
                    StringComparer.Ordinal);
                return Messages.Where(x => x.Role == "user" && !consumed.Contains(x.Id) && !RequestWithdrawn(x.Id)).ToArray();
            }
        }
    }
}
