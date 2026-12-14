using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    [CustomEditor(typeof(LocalizedFontProfile))]
    internal sealed class LocalizedFontProfileEditor : UnityEditor.Editor
    {
        private LocalizationConfig _config;
        private Dictionary<string, int> _locales;
        private bool _refreshRequired = true;

        private void OnEnable()
        {
            _config = LocalizationConfigEditorUtility.GetActiveConfig();
            EditorApplication.projectChanged += Invalidate;
            Undo.undoRedoPerformed += Invalidate;
            Undo.postprocessModifications += OnModifications;
        }

        private void OnDisable()
        {
            EditorApplication.projectChanged -= Invalidate;
            Undo.undoRedoPerformed -= Invalidate;
            Undo.postprocessModifications -= OnModifications;
        }

        private void Invalidate()
        {
            _refreshRequired = true;
            Repaint();
        }

        private UndoPropertyModification[] OnModifications(UndoPropertyModification[] changes)
        {
            Invalidate();
            return changes;
        }

        public override void OnInspectorGUI()
        {
            if (!LocalizationConfigEditorUtility.TryGetActiveConfig(out LocalizationConfig config))
            {
                EditorUiPage.Hint("Resolving localization config...");
                return;
            }

            if (_config != config)
            {
                _config = config;
                _refreshRequired = true;
            }

            if (_refreshRequired)
            {
                _locales = ReadLocaleCounts(_config);
                _refreshRequired = false;
            }

            if (!DrawLocaleSource())
            {
                return;
            }

            serializedObject.Update();

            using (EditorUiProperty.AuthoringBusyScope())
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("defaultFont"));
                DrawLocaleRows(serializedObject.FindProperty("localeFonts"));

                if (CanAuthor())
                {
                    serializedObject.ApplyModifiedProperties();
                }
            }

            DrawValidation();
            DrawApplyToPrefabs();
        }

        private void DrawApplyToPrefabs()
        {
            var profile = (LocalizedFontProfile)target;
            string folder = LocalizedFontPrefabs.ProjectFolder(profile);
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                $"Apply Default Font gives every text in the prefabs under {folder} the default font, so the Editor " +
                "shows what play shows. Locales still switch fonts at runtime.", MessageType.None);
            if (!GUILayout.Button("Apply Default Font To Prefabs") || !CanAuthor())
            {
                return;
            }

            if (!EditorUtility.DisplayDialog("Apply Default Font",
                    $"Change the font of every text in the prefabs under {folder}?", "Apply", "Cancel"))
            {
                return;
            }

            try
            {
                List<string> changed = LocalizedFontPrefabs.Apply(profile);
                Debug.Log($"Applied {profile.name}'s default font to {changed.Count} texts.\n" +
                    string.Join("\n", changed), profile);
            }
            catch (InvalidOperationException exception)
            {
                EditorUtility.DisplayDialog("Apply Default Font", exception.Message, "OK");
            }

            GUIUtility.ExitGUI();
        }

        /// <summary>Draws the config picker and its warnings; returns false when the selection changed.</summary>
        private bool DrawLocaleSource()
        {
            EditorGUI.BeginChangeCheck();
            var selected = (LocalizationConfig)EditorGUILayout.ObjectField(
                "Locale Source",
                _config,
                typeof(LocalizationConfig),
                false);

            if (EditorGUI.EndChangeCheck())
            {
                LocalizationConfigEditorUtility.SetActiveConfig(selected);
                Invalidate();
                return false;
            }

            EditorGUILayout.HelpBox(
                "Locale Source is the active config shared with Localization Manager. " +
                "It is an Editor selection; the font profile keeps only locale IDs and fonts.",
                MessageType.None);

            if (_config == null)
            {
                EditorGUILayout.HelpBox(
                    "Select a LocalizationConfig to choose locales. Multiple configs are not selected automatically.",
                    MessageType.Warning);
            }
            else if (_locales.Count == 0)
            {
                EditorGUILayout.HelpBox("Add locales in Localization Manager first.", MessageType.Warning);
            }
            else if (_locales.ContainsKey(string.Empty))
            {
                EditorGUILayout.HelpBox(
                    "The source contains an empty locale ID. Repair the config.",
                    MessageType.Warning);
            }

            if (GUILayout.Button("Refresh Locale Choices"))
            {
                Invalidate();
            }

            return true;
        }

        private void DrawLocaleRows(SerializedProperty rows)
        {
            for (int index = 0; index < rows.arraySize; index++)
            {
                if (DrawLocaleRow(rows, index))
                {
                    break;
                }
            }

            if (GUILayout.Button("Add Locale Font"))
            {
                int index = rows.arraySize++;
                SerializedProperty row = rows.GetArrayElementAtIndex(index);
                row.FindPropertyRelative("locale").stringValue = string.Empty;
                row.FindPropertyRelative("font").objectReferenceValue = null;
            }
        }

        /// <summary>Draws one locale font row and returns true when it was removed, which invalidates the loop.</summary>
        private bool DrawLocaleRow(SerializedProperty rows, int index)
        {
            SerializedProperty row = rows.GetArrayElementAtIndex(index);
            string value = row.FindPropertyRelative("locale").stringValue;

            using (EditorUiPage.Card())
            {
                using (new EditorGUI.DisabledScope(_config == null || _locales.Count == 0))
                {
                    if (GUILayout.Button(BuildLocaleLabel(value), EditorStyles.popup))
                    {
                        serializedObject.ApplyModifiedProperties();
                        ShowLocaleMenu(index, value);
                    }
                }

                EditorGUILayout.PropertyField(row.FindPropertyRelative("font"));

                if (GUILayout.Button("Remove Locale Font"))
                {
                    rows.DeleteArrayElementAtIndex(index);
                    return true;
                }
            }

            return false;
        }

        private string BuildLocaleLabel(string value)
        {
            string label = string.IsNullOrEmpty(value) ? "Select Locale" : value;
            bool known = _locales.TryGetValue(value.Trim(), out int count);

            if (!string.IsNullOrEmpty(value) && (!known || count != 1))
            {
                label += _config == null ? " (No locale source)" : known ? " (Ambiguous)" : " (Missing)";
            }

            return label;
        }

        private void DrawValidation()
        {
            try
            {
                ((LocalizedFontProfile)target).ValidateConfiguration();
            }
            catch (InvalidOperationException exception)
            {
                EditorGUILayout.HelpBox(exception.Message, MessageType.Warning);
            }
        }

        private void ShowLocaleMenu(int index, string current)
        {
            if (!CanAuthor() || target == null || _config == null)
            {
                return;
            }

            LocalizedFontProfile profile = (LocalizedFontProfile)target;
            LocalizationConfig config = _config;
            Dictionary<string, int> locales = ReadLocaleCounts(config);
            EditorUiSelectionSnapshot ownerSnapshot = new EditorUiSelectionSnapshot(profile);
            EditorUiSelectionSnapshot configSnapshot = new EditorUiSelectionSnapshot(config);
            GenericMenu menu = new GenericMenu();
            List<string> values = new List<string>(locales.Keys);
            values.Sort(StringComparer.OrdinalIgnoreCase);
            foreach (string locale in values)
            {
                if (string.IsNullOrEmpty(locale) || locales[locale] != 1)
                {
                    menu.AddDisabledItem(new GUIContent(
                        string.IsNullOrEmpty(locale) ? "Empty locale ID" : locale + " (Ambiguous)"));
                    continue;
                }

                SerializedProperty rows = serializedObject.FindProperty("localeFonts");
                bool assignedElsewhere = false;
                for (int rowIndex = 0; rowIndex < rows.arraySize; rowIndex++)
                {
                    if (rowIndex != index && string.Equals(locale, rows.GetArrayElementAtIndex(rowIndex)
                            .FindPropertyRelative("locale").stringValue.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        assignedElsewhere = true;
                        break;
                    }
                }

                if (assignedElsewhere)
                {
                    menu.AddDisabledItem(new GUIContent(locale + " (Already assigned)"));
                    continue;
                }

                string choice = locale;
                menu.AddItem(new GUIContent(choice), string.Equals(current, choice,
                    StringComparison.OrdinalIgnoreCase), () =>
                    ApplyLocale(profile, index, choice, config, ownerSnapshot, configSnapshot));
            }

            menu.ShowAsContext();
        }

        internal static Dictionary<string, int> ReadLocaleCounts(LocalizationConfig config)
        {
            Dictionary<string, int> locales = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (config == null)
            {
                return locales;
            }

            SerializedObject owner = new SerializedObject(config);
            SerializedProperty tables = owner.FindProperty("tables");
            for (int index = 0; index < tables.arraySize; index++)
            {
                string locale = tables.GetArrayElementAtIndex(index)
                    .FindPropertyRelative("locale").stringValue.Trim();
                locales.TryGetValue(locale, out int count);
                locales[locale] = count + 1;
            }

            return locales;
        }

        internal static bool ApplyLocale(LocalizedFontProfile profile, int index, string locale,
            LocalizationConfig config, EditorUiSelectionSnapshot ownerSnapshot,
            EditorUiSelectionSnapshot configSnapshot)
        {
            if (!CanAuthor() || profile == null || config == null ||
                ownerSnapshot == null || configSnapshot == null ||
                !ownerSnapshot.IsCurrent() || !configSnapshot.IsCurrent() ||
                LocalizationConfigEditorUtility.GetActiveConfig() != config ||
                string.IsNullOrWhiteSpace(locale))
            {
                return false;
            }

            Dictionary<string, int> choices = ReadLocaleCounts(config);
            if (!choices.TryGetValue(locale, out int count) || count != 1)
            {
                return false;
            }

            SerializedObject owner = new SerializedObject(profile);
            SerializedProperty rows = owner.FindProperty("localeFonts");
            if (index < 0 || index >= rows.arraySize)
            {
                return false;
            }

            for (int rowIndex = 0; rowIndex < rows.arraySize; rowIndex++)
            {
                if (rowIndex != index && string.Equals(locale, rows.GetArrayElementAtIndex(rowIndex)
                        .FindPropertyRelative("locale").stringValue.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            rows.GetArrayElementAtIndex(index).FindPropertyRelative("locale").stringValue = locale;
            owner.ApplyModifiedProperties();
            return true;
        }

        private static bool CanAuthor() =>
            !EditorUiProperty.IsAuthoringBusy();
    }
}
