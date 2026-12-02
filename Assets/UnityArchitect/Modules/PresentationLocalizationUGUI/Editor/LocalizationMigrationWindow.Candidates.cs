using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    internal sealed partial class LocalizationMigrationWindow : EditorWindow
    {
        private void DrawCandidates(bool editorBusy)
        {
            if (_candidates.Count == 0)
            {
                return;
            }

            GetCandidateCounts(out int ready, out int review, out int blocked, out int selected);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorUiLayout.DrawSectionHeader("3. Review and Apply");
                using (new EditorGUILayout.HorizontalScope())
                {
                    DrawSummary("Total", _candidates.Count);
                    DrawSummary("Ready", ready);
                    DrawSummary("Review", review);
                    DrawSummary("Blocked", blocked);
                    DrawSummary("Selected", selected);
                }

                DrawCandidateToolbar();
                DrawCandidateList();

                using (new EditorGUI.DisabledScope(editorBusy || selected == 0))
                {
                    if (EditorUiLayout.PrimaryButton(
                            $"Apply {selected} Selected Binding(s)"))
                    {
                        ApplySelected();
                    }
                }

                EditorGUILayout.LabelField(
                    "Apply saves bindings and fallback-locale entries to disk. " +
                    "Use version control to revert a successful migration; Undo is not supported. " +
                    "Translation for other locales remains an explicit " +
                    "Localization Manager task.",
                    EditorStyles.wordWrappedMiniLabel);
            }
        }

        private void DrawCandidateToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                _search = GUILayout.TextField(_search, EditorStyles.toolbarSearchField, GUILayout.MinWidth(160f));
                _filter = (CandidateFilter)EditorGUILayout.EnumPopup(
                    _filter,
                    EditorStyles.toolbarPopup,
                    GUILayout.Width(90f));

                if (EditorUiLayout.ToolbarButton(
                        "Select",
                        EditorUiMetrics.CompactActionWidth,
                        "Select every migration candidate that is ready."))
                {
                    SetReadySelection(true);
                }

                if (EditorUiLayout.ToolbarButton(
                        "Clear",
                        EditorUiMetrics.CompactActionWidth,
                        "Clear the migration candidate selection."))
                {
                    SetReadySelection(false);
                }
            }
        }

        private void DrawCandidateList()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll, GUILayout.MinHeight(180f));
            for (int index = 0; index < _candidates.Count; index++)
            {
                LocalizationMigrationService.Candidate candidate =
                    _candidates[index];
                if (!IsVisible(candidate))
                {
                    continue;
                }

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        using (new EditorGUI.DisabledScope(!candidate.CanApply))
                        {
                            candidate.IsSelected = EditorGUILayout.Toggle(candidate.IsSelected, GUILayout.Width(18f));
                        }

                        EditorGUILayout.LabelField(candidate.AssetPath, EditorStyles.boldLabel);
                        GUILayout.Label(GetStatus(candidate), EditorStyles.miniBoldLabel, GUILayout.Width(58f));
                    }

                    EditorGUILayout.LabelField("Object", candidate.DisplayPath);
                    EditorGUILayout.LabelField("Current Text", candidate.CurrentText, EditorStyles.wordWrappedLabel);
                    using (new EditorGUI.DisabledScope(!candidate.CanApply))
                    {
                        candidate.SuggestedKey = EditorGUILayout.TextField("Localization Key", candidate.SuggestedKey);
                    }

                    if (!string.IsNullOrEmpty(candidate.Warning))
                    {
                        EditorGUILayout.HelpBox(
                            candidate.Warning,
                            candidate.CanApply
                                ? MessageType.Warning
                                : MessageType.Error);
                    }
                }
            }
            EditorGUILayout.EndScrollView();
        }

        private void GetCandidateCounts(out int ready, out int review, out int blocked, out int selected)
        {
            ready = 0;
            review = 0;
            blocked = 0;
            selected = 0;
            for (int index = 0; index < _candidates.Count; index++)
            {
                LocalizationMigrationService.Candidate candidate =
                    _candidates[index];
                if (!candidate.CanApply)
                {
                    blocked++;
                }
                else if (!string.IsNullOrEmpty(candidate.Warning))
                {
                    review++;
                }
                else
                {
                    ready++;
                }

                if (candidate.CanApply && candidate.IsSelected)
                {
                    selected++;
                }
            }
        }

        private bool IsVisible(LocalizationMigrationService.Candidate candidate)
        {
            if (!string.IsNullOrWhiteSpace(_search) &&
                candidate.AssetPath.IndexOf(
                    _search,
                    StringComparison.OrdinalIgnoreCase) < 0 &&
                candidate.DisplayPath.IndexOf(
                    _search,
                    StringComparison.OrdinalIgnoreCase) < 0 &&
                candidate.CurrentText.IndexOf(
                    _search,
                    StringComparison.OrdinalIgnoreCase) < 0 &&
                candidate.SuggestedKey.IndexOf(
                    _search,
                    StringComparison.OrdinalIgnoreCase) < 0)
            {
                return false;
            }

            switch (_filter)
            {
                case CandidateFilter.Ready:
                    return candidate.CanApply &&
                           string.IsNullOrEmpty(candidate.Warning);
                case CandidateFilter.Review:
                    return candidate.CanApply &&
                           !string.IsNullOrEmpty(candidate.Warning);
                case CandidateFilter.Blocked:
                    return !candidate.CanApply;
                default:
                    return true;
            }
        }

        private static void DrawSummary(string label, int count)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.MinWidth(78f)))
            {
                EditorGUILayout.LabelField(count.ToString(), EditorStyles.boldLabel);
                EditorGUILayout.LabelField(label, EditorStyles.miniLabel);
            }
        }

        private static string GetStatus(LocalizationMigrationService.Candidate candidate)
        {
            if (!candidate.CanApply)
            {
                return "BLOCKED";
            }

            return string.IsNullOrEmpty(candidate.Warning)
                ? "READY"
                : "REVIEW";
        }

        private void SetReadySelection(bool isSelected)
        {
            for (int index = 0; index < _candidates.Count; index++)
            {
                LocalizationMigrationService.Candidate candidate =
                    _candidates[index];
                if (candidate.CanApply)
                {
                    candidate.IsSelected = isSelected;
                }
            }
        }
    }
}
