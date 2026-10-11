using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Quality.Editor
{
    [CustomEditor(typeof(QualityConfig))]
    public sealed class QualityConfigEditor : UnityEditor.Editor
    {
        private SerializedProperty _defaultPresetId;
        private SerializedProperty _presets;
        private string _validationMessage;
        private MessageType _validationMessageType;

        private void OnEnable()
        {
            _defaultPresetId = serializedObject.FindProperty(
                "defaultPresetId");
            _presets = serializedObject.FindProperty("presets");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorUiLayout.DrawSectionHeader("Quality Configuration");
            EditorGUILayout.HelpBox(
                "Preset IDs are stable save-data values. Unity Quality " +
                "Levels come from Project Settings > Quality; target builds " +
                "may remove levels that are not enabled for that platform.",
                MessageType.Info);

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                DrawDefaultPreset();
                EditorGUILayout.Space(6f);
                DrawPresets();
            }

            serializedObject.ApplyModifiedProperties();

            if (!string.IsNullOrEmpty(_validationMessage))
            {
                EditorGUILayout.HelpBox(
                    _validationMessage,
                    _validationMessageType);
            }

            EditorGUILayout.Space(6f);
            EditorUiLayout.DrawSectionHeader("Validation");
            if (EditorUiLayout.PrimaryButton("Validate Quality Config"))
            {
                ValidateConfig();
            }
        }

        private void DrawDefaultPreset()
        {
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int index = 0; index < _presets.arraySize; index++)
            {
                string id = _presets.GetArrayElementAtIndex(index).FindPropertyRelative("id").stringValue;
                counts.TryGetValue(id, out int count);
                counts[id] = count + 1;
            }
            List<string> choices = new List<string>();
            for (int index = 0; index < _presets.arraySize; index++)
            {
                string id = _presets.GetArrayElementAtIndex(index).FindPropertyRelative("id").stringValue;
                if (!string.IsNullOrWhiteSpace(id) && counts[id] == 1)
                {
                    choices.Add(id);
                }
            }
            int selected = choices.FindIndex(id => string.Equals(
                id, _defaultPresetId.stringValue, StringComparison.OrdinalIgnoreCase));
            if (selected < 0)
            {
                string current = _defaultPresetId.stringValue;
                string label = string.IsNullOrWhiteSpace(current) ? "None" :
                    counts.TryGetValue(current, out int count) && count > 1
                        ? "Ambiguous: " + current : "Missing: " + current;
                choices.Insert(0, label);
                using (new EditorGUI.DisabledScope(choices.Count == 1))
                {
                    int next = EditorGUILayout.Popup("Default Preset", 0, choices.ToArray());
                    if (next > 0)
                    {
                        _defaultPresetId.stringValue = choices[next];
                    }
                }
                EditorGUILayout.HelpBox("Choose a preset with a non-empty, unique ID.", MessageType.Warning);
                return;
            }
            int chosen = EditorGUILayout.Popup("Default Preset", selected, choices.ToArray());
            if (chosen != selected)
            {
                _defaultPresetId.stringValue = choices[chosen];
            }
        }

        private void DrawPresets()
        {
            string[] qualityNames = QualitySettings.names;

            EditorUiLayout.DrawSectionHeader("Presets");
            for (int index = 0; index < _presets.arraySize; index++)
            {
                SerializedProperty preset =
                    _presets.GetArrayElementAtIndex(index);
                SerializedProperty id = preset.FindPropertyRelative("id");
                SerializedProperty qualityLevelName =
                    preset.FindPropertyRelative("qualityLevelName");
                SerializedProperty targetFrameRate =
                    preset.FindPropertyRelative("targetFrameRate");
                SerializedProperty applyExpensiveChanges =
                    preset.FindPropertyRelative("applyExpensiveChanges");

                using (new EditorGUILayout.VerticalScope(
                           EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        id.stringValue = EditorGUILayout.TextField(
                            "Preset ID",
                            id.stringValue);
                        if (EditorUiLayout.CompactButton("×", 28f))
                        {
                            _presets.DeleteArrayElementAtIndex(index);
                            break;
                        }
                    }

                    DrawQualityLevelPopup(
                        qualityLevelName,
                        qualityNames);
                    targetFrameRate.intValue = EditorGUILayout.IntField(
                        "Target Frame Rate",
                        targetFrameRate.intValue);
                    applyExpensiveChanges.boolValue =
                        EditorGUILayout.Toggle(
                            "Apply Expensive Changes",
                            applyExpensiveChanges.boolValue);
                }
            }

            if (EditorUiLayout.CompactButton("Add Preset", 96f))
            {
                int index = _presets.arraySize;
                _presets.InsertArrayElementAtIndex(index);
                SerializedProperty preset =
                    _presets.GetArrayElementAtIndex(index);
                preset.FindPropertyRelative("id").stringValue =
                    CreateUniquePresetId();
                preset.FindPropertyRelative("qualityLevelName").stringValue =
                    qualityNames.Length > 0 ? qualityNames[0] : string.Empty;
                preset.FindPropertyRelative("targetFrameRate").intValue = -1;
                preset.FindPropertyRelative("applyExpensiveChanges")
                    .boolValue = true;
            }
        }

        private static void DrawQualityLevelPopup(
            SerializedProperty qualityLevelName,
            string[] qualityNames)
        {
            if (qualityNames.Length == 0)
            {
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.Popup(
                        "Unity Quality Level",
                        0,
                        new[] { "None" });
                }

                EditorGUILayout.HelpBox(
                    "Unity Quality Levels are unavailable. Stored value is preserved: " +
                    qualityLevelName.stringValue, MessageType.Warning);
                return;
            }

            int currentIndex = Array.FindIndex(
                qualityNames,
                item => string.Equals(
                    item,
                    qualityLevelName.stringValue,
                    StringComparison.OrdinalIgnoreCase));

            if (currentIndex < 0)
            {
                string missing = string.IsNullOrWhiteSpace(
                    qualityLevelName.stringValue)
                    ? "None"
                    : $"Missing: {qualityLevelName.stringValue}";
                string[] choices = new string[qualityNames.Length + 1];
                choices[0] = missing;
                Array.Copy(
                    qualityNames,
                    0,
                    choices,
                    1,
                    qualityNames.Length);
                int selection = EditorGUILayout.Popup(
                    "Unity Quality Level",
                    0,
                    choices);
                if (selection > 0)
                {
                    qualityLevelName.stringValue =
                        qualityNames[selection - 1];
                }

                return;
            }

            int nextIndex = EditorGUILayout.Popup(
                "Unity Quality Level",
                currentIndex,
                qualityNames);
            qualityLevelName.stringValue = qualityNames[nextIndex];
        }

        private string CreateUniquePresetId()
        {
            const string baseId = "new-preset";
            string candidate = baseId;
            int suffix = 2;

            while (ContainsPresetId(candidate))
            {
                candidate = $"{baseId}-{suffix}";
                suffix++;
            }

            return candidate;
        }

        private bool ContainsPresetId(string candidate)
        {
            for (int index = 0; index < _presets.arraySize; index++)
            {
                string id = _presets
                    .GetArrayElementAtIndex(index)
                    .FindPropertyRelative("id")
                    .stringValue;
                if (string.Equals(
                        id,
                        candidate,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private void ValidateConfig()
        {
            try
            {
                QualityConfig config = (QualityConfig)target;
                config.Validate();
                string[] qualityNames = QualitySettings.names;

                for (int index = 0; index < config.Presets.Count; index++)
                {
                    UnityQualityPresetConfig preset = config.Presets[index];
                    bool exists = Array.Exists(
                        qualityNames,
                        item => string.Equals(
                            item,
                            preset.QualityLevelName,
                            StringComparison.OrdinalIgnoreCase));
                    if (!exists)
                    {
                        throw new InvalidOperationException(
                            $"Quality preset '{preset.Id}' references " +
                            $"missing Unity quality level " +
                            $"'{preset.QualityLevelName}'.");
                    }
                }

                _validationMessage =
                    "Quality config is valid for the current Editor project.";
                _validationMessageType = MessageType.Info;
            }
            catch (Exception exception)
            {
                _validationMessage = exception.Message;
                _validationMessageType = MessageType.Error;
            }
        }
    }
}
