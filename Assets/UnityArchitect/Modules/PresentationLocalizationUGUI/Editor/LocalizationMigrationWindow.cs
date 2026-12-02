using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    internal sealed partial class LocalizationMigrationWindow : EditorWindow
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
            minSize = new Vector2(820f, 520f);
            _config = LocalizationConfigEditorUtility.GetActiveConfig();
        }

        private void OnGUI()
        {
            bool editorBusy =
                EditorUiProperty.IsAuthoringBusy();

            DrawHeader();
            DrawConfiguration();
            DrawScopes(editorBusy);
            DrawScanAction(editorBusy);
            DrawCandidates(editorBusy);
        }

        private static void DrawHeader()
        {
            EditorGUILayout.Space(EditorUiMetrics.OuterPadding);
            EditorUiLayout.DrawPageHeader(
                "Existing UI Localization",
                "Discover literal UI text, review generated keys, then " +
                "apply only the entries you approve.");
            EditorGUILayout.Space(EditorUiMetrics.InnerSpacing);
        }

        private void DrawConfiguration()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorUiLayout.DrawSectionHeader("1. Configuration");
                EditorGUI.BeginChangeCheck();
                _config = (LocalizationConfig)EditorGUILayout.ObjectField(
                    "Localization Config",
                    _config,
                    typeof(LocalizationConfig),
                    false);
                if (EditorGUI.EndChangeCheck())
                {
                    _candidates.Clear();
                }

                if (_config == null)
                {
                    EditorGUILayout.HelpBox(
                        "Assign the project LocalizationConfig before scanning.",
                        MessageType.Warning);
                }
                else
                {
                    EditorGUILayout.LabelField("Ready", "Fallback entries will be written only after Apply.");
                }
            }
        }

        private void DrawScopes(bool editorBusy)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorUiLayout.DrawSectionHeader(
                    "2. Scan Scope",
                    "Choose the complete Assets folder or add only selected folders, prefabs, and scenes.");

                if (_scopePaths.Count == 0)
                {
                    EditorGUILayout.HelpBox("No scan scope has been added.", MessageType.Info);
                }
                else
                {
                    DrawScopeRows(editorBusy);
                }

                DrawScopeActions(editorBusy);
            }
        }

        private void DrawScopeRows(bool editorBusy)
        {
            for (int index = 0; index < _scopePaths.Count; index++)
            {
                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                {
                    GUILayout.Label(EditorGUIUtility.IconContent("Folder Icon"), GUILayout.Width(20f), GUILayout.Height(18f));
                    EditorGUILayout.SelectableLabel(_scopePaths[index], GUILayout.Height(EditorGUIUtility.singleLineHeight));

                    using (new EditorGUI.DisabledScope(editorBusy))
                    {
                        if (EditorUiLayout.CompactButton("Remove"))
                        {
                            _scopePaths.RemoveAt(index);
                            _candidates.Clear();
                            index--;
                        }
                    }
                }
            }
        }

        private void DrawScopeActions(bool editorBusy)
        {
            using (new EditorGUI.DisabledScope(editorBusy))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (EditorUiLayout.CompactButton(
                        "Assets",
                        EditorUiMetrics.StandardActionWidth,
                        "Add the entire Assets folder to the scan scope.") &&
                    !AddScopePath(_scopePaths, "Assets"))
                {
                    ShowNotification(new GUIContent("The Assets folder is already included."));
                }

                if (EditorUiLayout.CompactButton(
                        "Selection",
                        EditorUiMetrics.StandardActionWidth,
                        "Add the selected Assets folders or objects.") &&
                    AddSelectionPaths(_scopePaths, Selection.objects) == 0)
                {
                    ShowNotification(
                        new GUIContent("Select an Assets folder, prefab, or scene in the Project window first."));
                }

                using (new EditorGUI.DisabledScope(_scopePaths.Count == 0))
                {
                    if (EditorUiLayout.CompactButton(
                            "Clear",
                            EditorUiMetrics.StandardActionWidth,
                            "Clear every migration scan scope."))
                    {
                        _scopePaths.Clear();
                        _candidates.Clear();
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
                if (EditorUiLayout.PrimaryButton("Scan and Build Preview"))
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

        internal static bool AddScopePath(List<string> scopePaths, string path)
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

        internal static int AddSelectionPaths(List<string> scopePaths, IReadOnlyList<UnityEngine.Object> selection)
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

        private void RunScan()
        {
            try
            {
                _candidates = LocalizationMigrationService.Scan(_config, _scopePaths);
                _scroll = Vector2.zero;
                if (_candidates.Count == 0)
                {
                    ShowNotification(new GUIContent( "No unmigrated literal UI text was found."));
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog("Localization Migration", exception.Message, "OK");
            }
        }

        private void ApplySelected()
        {
            try
            {
                int applied = LocalizationMigrationService.Apply(_config, _candidates);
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
                EditorUtility.DisplayDialog("Localization Migration", exception.Message, "OK");
            }
        }
    }
}
