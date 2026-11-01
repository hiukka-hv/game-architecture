using System;
using System.Collections.Generic;
using System.Linq;
using UnityAIWorkspace.Core.Knowledge;
using UnityEngine.UIElements;

namespace UnityAIWorkspace.Editor
{
    internal sealed class WorkspaceProjectMemoryView
    {
        private VisualElement host;
        private string query = "", notice = "";
        private bool showArchived;
        private readonly Dictionary<string, string> reviewNotes = new Dictionary<string, string>();
        private string title = "", statement = "", applicability = "", paths = "", reason = "";
        private string kind = "hypothesis", outcome = "unknown";

        internal void Draw(VisualElement parent)
        {
            host = parent;
            Render();
        }

        private void Render()
        {
            host.Clear();
            host.Add(Label("Shared Knowledge & Experience", "ua-section-title"));
            host.Add(Label("All Tasks use this project store. Module links help ranking; they do not restrict access. " +
                "Source freshness, claim verification and applicability are separate.", "ua-subtle"));
            if (!string.IsNullOrEmpty(notice)) host.Add(Label(notice, "ua-knowledge-info"));
            var search = new TextField("Search") { value = query };
            search.AddToClassList("ua-labeled-input");
            search.textEdition.placeholder = "Search project knowledge...";
            search.RegisterValueChangedCallback(e => { query = e.newValue; });
            host.Add(search);
            host.Add(WorkspaceTaskDashboard.ActionButton("Apply filter", Render));
            var archived = new Toggle("Show archived") { value = showArchived };
            archived.RegisterValueChangedCallback(e => { showArchived = e.newValue; Render(); });
            host.Add(archived);
            host.Add(WorkspaceTaskDashboard.ActionButton("Recover completed Task proposals", () => Run(() =>
            {
                var count = WorkspaceProjectMemoryService.RecoverCompletedProposals();
                notice = count + " new candidates recovered. Existing records and reviews were preserved.";
            })));
            host.Add(Label("Recovery imports only proposals journaled by completed turns; it never reruns an Agent or Tool. " +
                "It scans the current Task listing (up to 200 sessions).", "ua-subtle"));
            try
            {
                var data = WorkspaceProjectMemoryService.Store.Read();
                var records = data.Records.Where(x => showArchived || !x.Archived)
                    .Where(x => string.IsNullOrWhiteSpace(query) ||
                        (x.Title + " " + x.Statement + " " + x.Applicability).IndexOf(
                            query, StringComparison.OrdinalIgnoreCase) >= 0)
                    .OrderByDescending(x => x.UpdatedUtc).ToArray();
                host.Add(Label(records.Length + " matching records · project revision " + data.Revision, "ua-subtle"));
                var sources = new Dictionary<string, WorkspaceMemorySource>(StringComparer.Ordinal);
                var tasks = new Dictionary<string, UnityAIWorkspace.Core.Tasking.WorkspaceTaskSessionSnapshot>(StringComparer.Ordinal);
                foreach (var record in records.Take(40))
                    DrawRecord(record, data.Revision, WorkspaceProjectMemoryService.Assess(record, sources, tasks));
                if (records.Length > 40) host.Add(Label("Showing 40 records. Narrow the search to see more.", "ua-subtle"));
            }
            catch (Exception ex) { host.Add(Label("Project memory unavailable: " + ex.Message, "ua-amber")); }
            DrawComposer();
            WorkspaceTypography.ApplyTree(host);
        }

        private void DrawRecord(WorkspaceProjectMemoryRecord record, long revision, WorkspaceMemoryAssessment state)
        {
            var foldout = new Foldout { text = record.Title + " · " + record.Trust + " · " + state.Freshness, value = false };
            foldout.AddToClassList("ua-memory-record");
            foldout.style.minWidth = 0;
            foldout.Add(Label(record.Kind + " · reported outcome: " + record.Outcome +
                (record.Archived ? " · archived" : ""), "ua-subtle"));
            foldout.Add(Label(record.Statement, "ua-small"));
            foldout.Add(Label("Applies only when: " + record.Applicability, "ua-small"));
            foldout.Add(Label("Reason / learning: " + record.Reason, "ua-small"));
            foldout.Add(Label(state.Detail, state.Freshness == WorkspaceMemoryFreshness.Current ? "ua-subtle" : "ua-amber"));
            foldout.Add(Label("Verification: " + (string.IsNullOrWhiteSpace(record.VerificationNote) ?
                "No independent verification recorded." : record.VerificationNote), "ua-small"));
            foldout.Add(Label("Required capabilities: " + string.Join(", ", record.RequiredCapabilities), "ua-subtle"));
            foldout.Add(Label("Related Modules (optional): " + string.Join(", ", record.RelatedModuleIds), "ua-subtle"));
            foldout.Add(Label("Supporting Tasks: " + string.Join(", ", record.SupportingTaskIds), "ua-subtle"));
            foreach (var source in record.Sources)
                foldout.Add(Label(source.Path + " @ " + source.DependencyHash, "ua-subtle"));
            foreach (var evidence in record.Evidence)
                foldout.Add(Label(evidence.TaskId + " / session-tool:" + evidence.ReceiptId + ":" +
                    evidence.ContentHash, "ua-subtle"));
            foldout.Add(Label("Origin: " + record.Origin + "\nRecord: " + record.Id, "ua-subtle"));
            var note = new TextField("Review evidence and exact scope") { multiline = true };
            note.AddToClassList("ua-labeled-input");
            note.AddToClassList("ua-workspace-input-multiline");
            note.value = reviewNotes.TryGetValue(record.Id, out var saved) ? saved : "";
            note.RegisterValueChangedCallback(e => reviewNotes[record.Id] = e.newValue);
            foldout.Add(note);
            var verify = WorkspaceTaskDashboard.ActionButton("Record user verification", () => Run(() =>
            {
                WorkspaceProjectMemoryService.VerifyByReviewer(record.Id, note.value, revision);
                notice = "User review saved. Applicability must still be checked before reuse.";
            }));
            verify.SetEnabled(!record.Archived && state.Freshness == WorkspaceMemoryFreshness.Current);
            foldout.Add(verify);
            foldout.Add(Label("A user review confirms only its written scope. " +
                "It does not create automated runtime verification. Changed sources require new analysis/evidence.", "ua-subtle"));
            foldout.Add(WorkspaceTaskDashboard.ActionButton(record.Archived ? "Restore" : "Archive", () => Run(() =>
            {
                WorkspaceProjectMemoryService.SetArchived(record.Id, !record.Archived, revision);
                notice = record.Archived ? "Record restored." : "Record archived.";
            })));
            host.Add(foldout);
        }

        private void DrawComposer()
        {
            var add = new Foldout { text = "Add project knowledge or experience", value = false };
            add.AddToClassList("ua-memory-composer");
            var kinds = new DropdownField("Kind", new List<string> { "hypothesis", "fact", "strategy", "experience" }, kind);
            kinds.RegisterValueChangedCallback(e => kind = e.newValue); add.Add(kinds);
            Field(add, "Title", title, x => title = x);
            Field(add, "Statement or strategy", statement, x => statement = x, true);
            Field(add, "Applicability conditions", applicability, x => applicability = x, true);
            var outcomes = new DropdownField("Reported outcome", new List<string> { "unknown", "success", "failure", "mixed" }, outcome);
            outcomes.RegisterValueChangedCallback(e => outcome = e.newValue); add.Add(outcomes);
            Field(add, "Reason / what was learned", reason, x => reason = x, true);
            Field(add, "Source asset paths (one per line)", paths, x => paths = x, true);
            add.Add(Label("New entries are hypotheses. Source references establish provenance, not the truth of a claim.", "ua-subtle"));
            add.Add(WorkspaceTaskDashboard.ActionButton("Save candidate", () => Run(() =>
            {
                var data = WorkspaceProjectMemoryService.Store.Read();
                var record = WorkspaceProjectMemoryService.NewRecord(kind, title, statement, applicability, "user-candidate");
                record.Outcome = outcome; record.Reason = reason;
                foreach (var path in paths.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(x => x.Trim()).Distinct())
                    record.Sources.Add(WorkspaceProjectMemoryService.CaptureSource(path));
                WorkspaceProjectMemoryService.Store.Put(data.Revision, record);
                title = statement = applicability = reason = paths = "";
                notice = "Project candidate saved with source provenance.";
            })));
            host.Add(add);
        }

        private void Run(Action action)
        {
            try { action(); }
            catch (Exception ex) { notice = ex.Message; }
            Render();
        }
        private static void Field(VisualElement parent, string label, string value, Action<string> changed, bool multiline = false)
        {
            var field = new TextField(label) { value = value, multiline = multiline };
            field.AddToClassList("ua-labeled-input");
            if (multiline) field.AddToClassList("ua-workspace-input-multiline");
            field.RegisterValueChangedCallback(e => changed(e.newValue)); parent.Add(field);
        }
        private static Label Label(string text, string css)
        {
            var label = WorkspaceTaskDashboard.StyledLabel(text, css);
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.minWidth = 0;
            return label;
        }
    }
}
