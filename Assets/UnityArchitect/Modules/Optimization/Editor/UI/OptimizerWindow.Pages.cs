using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    public sealed partial class OptimizerWindow : EditorWindow
    {
        private void DrawPage()
        {
            if (_content == null)
            {
                return;
            }

            _content.Clear();
            switch (_page)
            {
                case Page.Overview:
                    DrawOverview();
                    break;
                case Page.Size:
                    DrawSize();
                    break;
                case Page.Analysis:
                    DrawAnalysis();
                    break;
                case Page.Plan:
                    DrawPlan();
                    break;
                case Page.Profiles:
                    DrawProfiles();
                    break;
                case Page.History:
                    DrawHistory();
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        private void DrawOverview()
        {
            AddPageTitle("Overview");
            if (_analysis == null)
            {
                AddEmpty(
                    "No snapshot yet. Analyze Project captures textures, " +
                    "audio, importer state, and the latest BuildReport.");
                DrawEvidence();
                return;
            }

            VisualElement cards = new VisualElement();
            cards.AddToClassList("summary-row");
            AddSummaryCard(
                cards,
                _analysis.Snapshot.Assets.Count.ToString(),
                "Assets analyzed");
            AddSummaryCard(
                cards,
                _analysis.Findings.Count.ToString(),
                "Findings");
            AddSummaryCard(
                cards,
                CountSafeChanges().ToString(),
                "Safe changes");
            AddSummaryCard(
                cards,
                CountApprovedReviewChanges().ToString(),
                "Approved review changes");
            AddSummaryCard(
                cards,
                (_plan?.Changes.Count ?? 0).ToString(),
                "Field changes planned");
            OptimizationSizeSnapshot size = _analysis.SizeSnapshot;
            if (size != null)
            {
                AddSummaryCard(
                    cards,
                    FormatBytes(size.SourceBytes),
                    "Source files · Calculated");
                AddSummaryCard(
                    cards,
                    size.NativeMemoryBytes > 0L
                        ? FormatBytes(size.NativeMemoryBytes)
                        : "Unavailable",
                    "Editor native memory · Measured");
                AddSummaryCard(
                    cards,
                    size.Build.IsAvailable && size.Build.MatchesTarget
                        ? FormatBytes(size.Build.TotalBytes)
                        : "Unavailable",
                    "Build output · Measured");
            }
            _content.Add(cards);

            Label captured = new Label(
                $"Snapshot: {_analysis.Snapshot.CapturedAtUtc:u} · " +
                $"{_analysis.Snapshot.UnityVersion} · " +
                $"{_analysis.Snapshot.Platform.DisplayName}");
            captured.AddToClassList("muted-label");
            _content.Add(captured);
            DrawEvidence();
        }

        private void DrawAnalysis()
        {
            AddPageTitle("Analysis");
            if (_analysis == null)
            {
                AddEmpty("Analyze Project to create a current finding list.");
                return;
            }

            _content.Add(new HelpBox(
                "Policy Changes align managed default fields with the config; they do not imply savings. " +
                "Optimization Findings highlight costs to review, including on assets already matching policy. " +
                "They do not add automatic changes. Measure the outcome on your target platform.",
                HelpBoxMessageType.Info));
            _findingPage = DrawPagination(_analysis.Findings.Count, _findingPage,
                page => { _findingPage = page; DrawPage(); });
            for (int index = _findingPage * RowsPerPage;
                 index < Math.Min(_analysis.Findings.Count, (_findingPage + 1) * RowsPerPage); index++)
            {
                AddFinding(_analysis.Findings[index]);
            }

            if (_analysis.Findings.Count == 0)
            {
                AddEmpty("No findings for the selected config and rules.");
            }
        }

        private void DrawPlan()
        {
            AddPageTitle("Optimization Plan");
            if (_plan == null || _plan.Changes.Count == 0)
            {
                AddEmpty("Analyze Project to build a change plan.");
                return;
            }

            _content.Add(new HelpBox(
                "Safe changes use Apply Safe Changes. For Review Required " +
                "items, select only the individual field differences you " +
                "reviewed, then use Apply Approved. Manual Action items " +
                "remain manual. Override Sample Rate policy and Hz are one " +
                "paired decision.",
                HelpBoxMessageType.Info));

            VisualElement selectionActions = new VisualElement();
            selectionActions.AddToClassList("finding-actions");
            Button selectAll = new Button(() => SetAllReviewChangesApproved(true))
            {
                text = "Select All",
                tooltip = "Select every Review Required change across all pages. Does not apply changes."
            };
            selectAll.SetEnabled(!IsEditorBusy() && !_isSnapshotStale);
            selectionActions.Add(selectAll);
            Button clearSelection = new Button(() => SetAllReviewChangesApproved(false))
            {
                text = "Clear Selection"
            };
            clearSelection.SetEnabled(!IsEditorBusy() && _approvedReviewChangeKeys.Count > 0);
            selectionActions.Add(clearSelection);
            selectionActions.Add(new Label($"{_approvedReviewChangeKeys.Count} selected across all pages"));
            _content.Add(selectionActions);

            _planPage = DrawPagination(_plan.Changes.Count, _planPage,
                page => { _planPage = page; DrawPage(); });
            for (int index = _planPage * RowsPerPage;
                 index < Math.Min(_plan.Changes.Count, (_planPage + 1) * RowsPerPage); index++)
            {
                AddPlanChange(_plan.Changes[index]);
            }
        }

        private int DrawPagination(int count, int page, Action<int> select)
        {
            int lastPage = Math.Max(0, (count - 1) / RowsPerPage);
            page = Math.Max(0, Math.Min(page, lastPage));
            int selected = page;
            VisualElement navigation = new VisualElement();
            navigation.AddToClassList("finding-actions");
            Button previous = new Button(() => select(selected - 1)) { text = "Previous" };
            previous.SetEnabled(page > 0);
            navigation.Add(previous);
            navigation.Add(new Label($"Page {page + 1}/{lastPage + 1} · {count} items"));
            Button next = new Button(() => select(selected + 1)) { text = "Next" };
            next.SetEnabled(page < lastPage);
            navigation.Add(next);
            _content.Add(navigation);
            return page;
        }

        private void DrawHistory()
        {
            AddPageTitle("Change History");
            IReadOnlyList<string> restorePoints =
                _restoreService.GetRestorePoints();
            if (restorePoints.Count == 0)
            {
                AddEmpty("No restore points have been created.");
                return;
            }

            for (int index = 0; index < restorePoints.Count; index++)
            {
                string path = restorePoints[index];
                var row = new VisualElement();
                row.AddToClassList("finding-row");
                row.Add(new Label(Path.GetFileNameWithoutExtension(path)));
                Label location = new Label(path);
                location.AddToClassList("finding-meta");
                row.Add(location);

                if (index == 0)
                {
                    var restore = new Button(() => RestoreLatest())
                    {
                        text = "Restore Latest"
                    };
                    restore.SetEnabled(!IsEditorBusy());
                    row.Add(restore);
                }

                _content.Add(row);
            }
        }

        private void DrawEvidence()
        {
            AddPageTitle("Evidence");
            IReadOnlyList<OptimizationModels.EvidenceEntry> evidence =
                OptimizationEvidenceCatalog.Create();
            for (int index = 0; index < evidence.Count; index++)
            {
                OptimizationModels.EvidenceEntry entry = evidence[index];
                var row = new VisualElement();
                row.AddToClassList("finding-row");
                row.Add(new Label(entry.Title));
                Label meta = new Label(
                    $"{entry.Applicability} · Reviewed {entry.VerifiedDate}");
                meta.AddToClassList("finding-meta");
                row.Add(meta);
                row.Add(new Button(
                    () => Application.OpenURL(entry.DocumentationUrl))
                {
                    text = "Open Documentation"
                });
                _content.Add(row);
            }
        }

        private void AddPlanChange(
            OptimizationModels.OptimizationPlanChange change)
        {
            var row = new VisualElement();
            row.AddToClassList("finding-row");
            row.AddToClassList(
                change.Safety == OptimizationModels.ChangeSafety.Safe
                    ? "safe"
                    : "review");

            Label title = new Label(string.IsNullOrEmpty(change.PlatformName)
                ? change.Property.ToString()
                : change.PlatformName + " · " + change.Property);
            title.AddToClassList("finding-title");
            row.Add(title);
            row.Add(new Label(
                change.ExpectedValue.ToDisplayString(change.Property) +
                " → " +
                change.DesiredValue.ToDisplayString(change.Property)));
            row.Add(new Label(change.Reason));

            Label meta = new Label(
                $"{change.Safety} · {change.Scope} · {change.AssetPath}");
            meta.AddToClassList("finding-meta");
            row.Add(meta);

            var actions = new VisualElement();
            actions.AddToClassList("finding-actions");
            actions.Add(new Button(() => SelectAsset(change.AssetPath))
            {
                text = "Select Asset"
            });
            if (change.Safety ==
                OptimizationModels.ChangeSafety.ReviewRequired)
            {
                var approval = new Toggle("Approved")
                {
                    value = _approvedReviewChangeKeys.Contains(
                        change.SelectionKey)
                };
                approval.SetEnabled(!IsEditorBusy() && !_isSnapshotStale);
                approval.RegisterValueChangedCallback(
                    value => SetReviewChangeApproval(
                        change,
                        value.newValue));
                actions.Add(approval);
            }

            row.Add(actions);
            _content.Add(row);
        }

        private void AddFinding(
            OptimizationModels.OptimizationFinding finding)
        {
            var row = new VisualElement();
            row.AddToClassList("finding-row");
            row.AddToClassList(
                finding.Safety == OptimizationModels.ChangeSafety.Safe
                    ? "safe"
                    : "review");

            string category = finding.RuleId.StartsWith("import.policy.", StringComparison.Ordinal)
                ? "Policy Change" : "Optimization Finding";
            Label title = new Label(category + ": " + finding.Title);
            title.AddToClassList("finding-title");
            row.Add(title);
            row.Add(new Label(finding.Details));
            string sizeText;
            if (finding.RuleId.StartsWith(
                    "size.budget.",
                    StringComparison.Ordinal) &&
                finding.CurrentBytes > finding.EstimatedBytes)
            {
                sizeText = FormatBytes(
                    finding.CurrentBytes - finding.EstimatedBytes) +
                    " over budget";
            }
            else if (finding.AssetKind ==
                     OptimizationModels.AssetKind.Build)
            {
                sizeText = finding.CurrentBytes > 0L
                    ? FormatBytes(finding.CurrentBytes) + " measured"
                    : "No size measurement";
            }
            else
            {
                sizeText = finding.CurrentBytes <= 0L && finding.EstimatedBytes <= 0L
                    ? "Size impact unavailable; reimport and rebuild to measure"
                    : FormatBytes(finding.EstimatedSavingsBytes) +
                           " potential";
            }

            Label meta = new Label(
                $"{finding.Safety} · {finding.EvidenceKind} · " +
                $"{sizeText} · {finding.AssetPath}");
            meta.AddToClassList("finding-meta");
            row.Add(meta);

            if (finding.AssetKind != OptimizationModels.AssetKind.Build)
            {
                var actions = new VisualElement();
                actions.AddToClassList("finding-actions");
                actions.Add(new Button(() => SelectAsset(finding.AssetPath))
                {
                    text = "Select Asset"
                });
                row.Add(actions);
            }

            _content.Add(row);
        }

        private void AddPageTitle(string title)
        {
            Label label = new Label(title);
            label.AddToClassList("page-title");
            _content.Add(label);
        }

        private void AddEmpty(string message)
        {
            Label label = new Label(message);
            label.AddToClassList("empty-state");
            _content.Add(label);
        }

        private static void AddSummaryCard(
            VisualElement parent,
            string value,
            string label)
        {
            var card = new VisualElement();
            card.AddToClassList("summary-card");
            Label valueLabel = new Label(value);
            valueLabel.AddToClassList("summary-value");
            card.Add(valueLabel);
            Label title = new Label(label);
            title.AddToClassList("summary-label");
            card.Add(title);
            parent.Add(card);
        }

        private static void SelectAsset(string path)
        {
            UnityEngine.Object asset =
                AssetDatabase.LoadMainAssetAtPath(path);
            if (asset != null)
            {
                Selection.activeObject = asset;
                EditorGUIUtility.PingObject(asset);
            }
        }
    }
}
