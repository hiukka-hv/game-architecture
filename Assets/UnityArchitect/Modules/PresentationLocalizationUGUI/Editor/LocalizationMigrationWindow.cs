using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    internal sealed class LocalizationMigrationWindow : EditorWindow
    {
        private enum CandidateFilter
        {
            All,
            Ready,
            Review,
            Blocked
        }

        private readonly List<string> _scopePaths = new List<string>();
        private List<LocalizationMigrationService.Candidate> _candidates =
            new List<LocalizationMigrationService.Candidate>();
        private LocalizationConfig _config;
        private CandidateFilter _filter;
        private string _search = string.Empty;
        private Vector2 _scroll;

        [MenuItem(
            "Tools/Unity Architect/Localization/Migrate Existing UI")]
        private static void Open()
        {
            LocalizationMigrationWindow window =
                GetWindow<LocalizationMigrationWindow>();
            window.titleContent = new GUIContent(
                "Localization Migration",
                EditorGUIUtility.IconContent("Localization").image);
            window.minSize = new Vector2(820f, 520f);
            window.Show();
        }

        private void OnEnable()
        {
            _config = LocalizationConfigEditorUtility.GetActiveConfig();
        }

        private void OnGUI()
        {
            bool editorBusy =
                EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling ||
                EditorApplication.isUpdating;

            DrawHeader();
            DrawConfiguration();
            DrawScopes(editorBusy);
            DrawScanAction(editorBusy);
            DrawCandidates(editorBusy);
        }

        private static void DrawHeader()
        {
            EditorGUILayout.Space(8f);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(8f);
                GUILayout.Label(
                    EditorGUIUtility.IconContent("d_TextAsset Icon"),
                    GUILayout.Width(34f),
                    GUILayout.Height(34f));
                using (new EditorGUILayout.VerticalScope())
                {
                    EditorGUILayout.LabelField(
                        "Existing UI Localization",
                        EditorStyles.largeLabel);
                    EditorGUILayout.LabelField(
                        "Discover literal UI text, review generated keys, " +
                        "then apply only the entries you approve.",
                        EditorStyles.wordWrappedMiniLabel);
                }
                GUILayout.Space(8f);
            }
            EditorGUILayout.Space(4f);
        }

        private void DrawConfiguration()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    "1. Configuration",
                    EditorStyles.boldLabel);
                _config = (LocalizationConfig)EditorGUILayout.ObjectField(
                    "Localization Config",
                    _config,
                    typeof(LocalizationConfig),
                    false);

                if (_config == null)
                {
                    EditorGUILayout.HelpBox(
                        "Assign the project LocalizationConfig before scanning.",
                        MessageType.Warning);
                }
                else
                {
                    EditorGUILayout.LabelField(
                        "Ready",
                        "Fallback entries will be written only after Apply.");
                }
            }
        }

        private void DrawScopes(bool editorBusy)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    "2. Scan Scope",
                    EditorStyles.boldLabel);
                EditorGUILayout.LabelField(
                    "Choose the complete Assets folder or add only selected " +
                    "folders, prefabs, and scenes.",
                    EditorStyles.wordWrappedMiniLabel);

                if (_scopePaths.Count == 0)
                {
                    EditorGUILayout.HelpBox(
                        "No scan scope has been added.",
                        MessageType.Info);
                }
                else
                {
                    for (int index = 0; index < _scopePaths.Count; index++)
                    {
                        using (new EditorGUILayout.HorizontalScope(
                                   EditorStyles.helpBox))
                        {
                            GUILayout.Label(
                                EditorGUIUtility.IconContent("Folder Icon"),
                                GUILayout.Width(20f),
                                GUILayout.Height(18f));
                            EditorGUILayout.SelectableLabel(
                                _scopePaths[index],
                                GUILayout.Height(
                                    EditorGUIUtility.singleLineHeight));
                            using (new EditorGUI.DisabledScope(editorBusy))
                            {
                                if (GUILayout.Button(
                                        "Remove",
                                        GUILayout.Width(70f)))
                                {
                                    _scopePaths.RemoveAt(index);
                                    _candidates.Clear();
                                    index--;
                                }
                            }
                        }
                    }
                }

                using (new EditorGUI.DisabledScope(editorBusy))
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Add Entire Assets"))
                    {
                        if (!AddScopePath(_scopePaths, "Assets"))
                        {
                            ShowNotification(
                                new GUIContent(
                                    "The Assets folder is already included."));
                        }
                    }

                    if (GUILayout.Button("Add Selected Assets"))
                    {
                        int added = AddSelectionPaths(
                            _scopePaths,
                            Selection.objects);
                        if (added == 0)
                        {
                            ShowNotification(
                                new GUIContent(
                                    "Select an Assets folder, prefab, or " +
                                    "scene in the Project window first."));
                        }
                    }

                    using (new EditorGUI.DisabledScope(
                               _scopePaths.Count == 0))
                    {
                        if (GUILayout.Button(
                                "Clear",
                                GUILayout.Width(64f)))
                        {
                            _scopePaths.Clear();
                            _candidates.Clear();
                        }
                    }
                }
            }
        }

        private void DrawScanAction(bool editorBusy)
        {
            bool canScan =
                !editorBusy &&
                _config != null &&
                _scopePaths.Count > 0;
            using (new EditorGUI.DisabledScope(!canScan))
            {
                if (GUILayout.Button(
                        "Scan and Build Preview",
                        GUILayout.Height(30f)))
                {
                    RunScan();
                }
            }

            if (editorBusy)
            {
                EditorGUILayout.HelpBox(
                    "Migration is disabled while Unity is playing, " +
                    "compiling, or importing assets.",
                    MessageType.Info);
            }
        }

        private void DrawCandidates(bool editorBusy)
        {
            if (_candidates.Count == 0)
            {
                return;
            }

            GetCandidateCounts(
                out int ready,
                out int review,
                out int blocked,
                out int selected);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    "3. Review and Apply",
                    EditorStyles.boldLabel);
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

                using (new EditorGUI.DisabledScope(
                           editorBusy ||
                           selected == 0))
                {
                    if (GUILayout.Button(
                            $"Apply {selected} Selected Binding(s)",
                            GUILayout.Height(32f)))
                    {
                        ApplySelected();
                    }
                }

                EditorGUILayout.LabelField(
                    "Apply adds bindings and fallback-locale entries only. " +
                    "Translation for other locales remains an explicit " +
                    "Localization Manager task.",
                    EditorStyles.wordWrappedMiniLabel);
            }
        }

        private void DrawCandidateToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                _search = GUILayout.TextField(
                    _search,
                    EditorStyles.toolbarSearchField,
                    GUILayout.MinWidth(160f));
                _filter = (CandidateFilter)EditorGUILayout.EnumPopup(
                    _filter,
                    EditorStyles.toolbarPopup,
                    GUILayout.Width(90f));

                if (GUILayout.Button(
                        "Select Ready",
                        EditorStyles.toolbarButton,
                        GUILayout.Width(88f)))
                {
                    SetReadySelection(true);
                }

                if (GUILayout.Button(
                        "Clear Selection",
                        EditorStyles.toolbarButton,
                        GUILayout.Width(96f)))
                {
                    SetReadySelection(false);
                }
            }
        }

        private void DrawCandidateList()
        {
            _scroll = EditorGUILayout.BeginScrollView(
                _scroll,
                GUILayout.MinHeight(180f));
            for (int index = 0; index < _candidates.Count; index++)
            {
                LocalizationMigrationService.Candidate candidate =
                    _candidates[index];
                if (!IsVisible(candidate))
                {
                    continue;
                }

                using (new EditorGUILayout.VerticalScope(
                           EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        using (new EditorGUI.DisabledScope(
                                   !candidate.CanApply))
                        {
                            candidate.IsSelected = EditorGUILayout.Toggle(
                                candidate.IsSelected,
                                GUILayout.Width(18f));
                        }

                        EditorGUILayout.LabelField(
                            candidate.AssetPath,
                            EditorStyles.boldLabel);
                        GUILayout.Label(
                            GetStatus(candidate),
                            EditorStyles.miniBoldLabel,
                            GUILayout.Width(58f));
                    }

                    EditorGUILayout.LabelField(
                        "Object",
                        candidate.DisplayPath);
                    EditorGUILayout.LabelField(
                        "Current Text",
                        candidate.CurrentText,
                        EditorStyles.wordWrappedLabel);
                    using (new EditorGUI.DisabledScope(
                               !candidate.CanApply))
                    {
                        candidate.SuggestedKey = EditorGUILayout.TextField(
                            "Localization Key",
                            candidate.SuggestedKey);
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

        internal static bool AddScopePath(
            List<string> scopePaths,
            string path)
        {
            if (scopePaths == null)
            {
                throw new ArgumentNullException(nameof(scopePaths));
            }

            string normalized = path?.Replace('\\', '/');
            if (string.IsNullOrWhiteSpace(normalized) ||
                (!string.Equals(
                     normalized,
                     "Assets",
                     StringComparison.Ordinal) &&
                 !normalized.StartsWith(
                     "Assets/",
                     StringComparison.Ordinal)) ||
                scopePaths.Contains(normalized))
            {
                return false;
            }

            scopePaths.Add(normalized);
            return true;
        }

        internal static int AddSelectionPaths(
            List<string> scopePaths,
            IReadOnlyList<UnityEngine.Object> selection)
        {
            if (scopePaths == null)
            {
                throw new ArgumentNullException(nameof(scopePaths));
            }

            if (selection == null)
            {
                return 0;
            }

            int added = 0;
            for (int index = 0; index < selection.Count; index++)
            {
                UnityEngine.Object selected = selection[index];
                string path = selected == null
                    ? null
                    : AssetDatabase.GetAssetPath(selected);
                bool isSupported =
                    !string.IsNullOrEmpty(path) &&
                    (AssetDatabase.IsValidFolder(path) ||
                     path.EndsWith(
                         ".prefab",
                         StringComparison.OrdinalIgnoreCase) ||
                     path.EndsWith(
                         ".unity",
                         StringComparison.OrdinalIgnoreCase));
                if (!isSupported)
                {
                    continue;
                }

                if (AddScopePath(scopePaths, path))
                {
                    added++;
                }
            }

            return added;
        }

        private static void DrawSummary(string label, int count)
        {
            using (new EditorGUILayout.VerticalScope(
                       EditorStyles.helpBox,
                       GUILayout.MinWidth(78f)))
            {
                EditorGUILayout.LabelField(
                    count.ToString(),
                    EditorStyles.boldLabel);
                EditorGUILayout.LabelField(
                    label,
                    EditorStyles.miniLabel);
            }
        }

        private void GetCandidateCounts(
            out int ready,
            out int review,
            out int blocked,
            out int selected)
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

        private bool IsVisible(
            LocalizationMigrationService.Candidate candidate)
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

        private static string GetStatus(
            LocalizationMigrationService.Candidate candidate)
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

        private void RunScan()
        {
            try
            {
                _candidates = LocalizationMigrationService.Scan(
                    _config,
                    _scopePaths);
                _scroll = Vector2.zero;
                if (_candidates.Count == 0)
                {
                    ShowNotification(
                        new GUIContent(
                            "No unmigrated literal UI text was found."));
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog(
                    "Localization Migration",
                    exception.Message,
                    "OK");
            }
        }

        private void ApplySelected()
        {
            try
            {
                int applied = LocalizationMigrationService.Apply(
                    _config,
                    _candidates);
                RunScan();
                EditorUtility.DisplayDialog(
                    "Localization Migration",
                    $"Migrated {applied} UI text binding(s). " +
                    "Translate missing locale values in Localization " +
                    "Manager, then run validation.",
                    "OK");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog(
                    "Localization Migration",
                    exception.Message,
                    "OK");
            }
        }
    }
}
