using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Quality.Editor
{
    [CustomEditor(typeof(QualityConfig))]
    public sealed partial class QualityConfigEditor : UnityEditor.Editor
    {
        private const double QualityNamesPollSeconds = 0.5d;
        private const float RemoveButtonWidth = 28f;
        private const float AddButtonWidth = 96f;
        private SerializedProperty _defaultPresetId;
        private string[] _qualityNames = Array.Empty<string>();
        private ChoiceSnapshot _defaultChoices;
        private ChoiceSnapshot[] _levelChoices = Array.Empty<ChoiceSnapshot>();
        private bool _snapshotDirty = true;
        private bool _isEnabled;
        private int _dirtyCount;
        private double _nextQualityPoll;

        private SerializedProperty _presets;
        private string _validationMessage;
        private MessageType _validationMessageType;

        private void OnEnable()
        {
            _defaultPresetId = serializedObject.FindProperty("defaultPresetId");
            _presets = serializedObject.FindProperty("presets");
            _isEnabled = true;
            EditorApplication.projectChanged += InvalidateSnapshot;
            Undo.undoRedoPerformed += InvalidateSnapshot;
            EditorApplication.update += PollQualityNames;
            UpdateQualityNames(QualitySettings.names);
            _snapshotDirty = true;
        }

        private void OnDisable()
        {
            _isEnabled = false;
            EditorApplication.projectChanged -= InvalidateSnapshot;
            Undo.undoRedoPerformed -= InvalidateSnapshot;
            EditorApplication.update -= PollQualityNames;
            _defaultChoices = null;
            _levelChoices = Array.Empty<ChoiceSnapshot>();
        }

        private void InvalidateSnapshot()
        {
            _snapshotDirty = true;
            _validationMessage = null;
            Repaint();
        }

        private void PollQualityNames()
        {
            if (!_isEnabled || EditorApplication.timeSinceStartup < _nextQualityPoll)
            {
                return;
            }

            _nextQualityPoll = EditorApplication.timeSinceStartup + QualityNamesPollSeconds;
            UpdateQualityNames(QualitySettings.names);
        }

        private void UpdateQualityNames(string[] names)
        {
            bool unchanged = names.Length == _qualityNames.Length;
            for (int index = 0; unchanged && index < names.Length; index++)
            {
                unchanged = string.Equals(names[index], _qualityNames[index], StringComparison.Ordinal);
            }

            if (unchanged)
            {
                return;
            }

            _qualityNames = (string[])names.Clone();
            InvalidateSnapshot();
        }

        private void EnsureSnapshots()
        {
            if (_dirtyCount != EditorUtility.GetDirtyCount(target))
            {
                _snapshotDirty = true;
                _validationMessage = null;
            }

            if (!_snapshotDirty)
            {
                return;
            }

            _defaultChoices = new ChoiceSnapshot(_defaultPresetId.stringValue, GetPresetIds());
            _levelChoices = new ChoiceSnapshot[_presets.arraySize];
            for (int index = 0; index < _presets.arraySize; index++)
            {
                string stored = _presets.GetArrayElementAtIndex(index)
                    .FindPropertyRelative("qualityLevelName").stringValue;
                _levelChoices[index] = new ChoiceSnapshot(stored, _qualityNames);
            }

            _dirtyCount = EditorUtility.GetDirtyCount(target);
            _snapshotDirty = false;
        }

        private string[] GetPresetIds()
        {
            string[] ids = new string[_presets.arraySize];
            for (int index = 0; index < ids.Length; index++)
            {
                ids[index] = _presets.GetArrayElementAtIndex(index).FindPropertyRelative("id").stringValue;
            }

            return ids;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EnsureSnapshots();

            using (EditorUiPage.Card("Quality Configuration"))
            {
                EditorUiPage.Hint(
                    "Preset IDs are stable save-data values. Unity Quality " +
                    "Levels come from Project Settings > Quality; target builds " +
                    "may remove levels that are not enabled for that platform.");

                using (new EditorGUI.DisabledScope(EditorUiProperty.IsAuthoringBusy()))
                {
                    DrawDefaultPreset();
                    EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
                    DrawPresets();
                }

                if (serializedObject.ApplyModifiedProperties())
                {
                    InvalidateSnapshot();
                }

                if (!string.IsNullOrEmpty(_validationMessage))
                {
                    EditorGUILayout.HelpBox(_validationMessage, _validationMessageType);
                }
            }

            using (EditorUiPage.Card("Validation"))
            {
                if (EditorUiLayout.PrimaryButton("Validate Quality Config"))
                {
                    ValidateConfig();
                }
            }
        }

        private void DrawDefaultPreset()
        {
            DrawChoice("Default Preset", _defaultPresetId, _defaultChoices, true);
        }

        private void DrawChoice(string label, SerializedProperty property, ChoiceSnapshot snapshot, bool isDefault)
        {
            using (new EditorGUI.DisabledScope(snapshot.Values.Length == 0))
            {
                EditorGUI.BeginChangeCheck();
                int chosen = EditorGUILayout.Popup(label, snapshot.SelectedIndex, snapshot.Labels);
                if (EditorGUI.EndChangeCheck())
                {
                    // Recheck the owner at the commit boundary, including changes during a popup.
                    string[] current = isDefault ? GetPresetIds() : QualitySettings.names;
                    ApplyChoice(property, snapshot, chosen, current);
                    InvalidateSnapshot();
                }
            }

            if (!snapshot.HasUniqueSelection)
            {
                EditorGUILayout.HelpBox(
                    "Stored value is preserved. Choose a non-empty, unique entry from the owning configuration.",
                    MessageType.Warning);
            }
        }

        private static bool ApplyChoice(
            SerializedProperty property,
            ChoiceSnapshot snapshot,
            int selected,
            string[] source)
        {
            int valueIndex = selected - snapshot.PlaceholderCount;
            if (selected == snapshot.SelectedIndex || valueIndex < 0 ||
                valueIndex >= snapshot.Values.Length ||
                !string.Equals(property.stringValue, snapshot.StoredValue, StringComparison.Ordinal))
            {
                return false;
            }

            string value = snapshot.Values[valueIndex];
            int matches = 0;
            foreach (string candidate in source)
            {
                if (string.Equals(candidate?.Trim(), value.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    matches++;
                }
            }

            if (matches != 1 || Array.IndexOf(source, value) < 0)
            {
                return false;
            }

            property.stringValue = value;
            return true;
        }

        private void DrawPresets()
        {
            using (EditorUiPage.Card("Presets"))
            {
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

                    using (EditorUiPage.Card())
                    {
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            id.stringValue = EditorGUILayout.TextField("Preset ID", id.stringValue);
                            if (EditorUiLayout.CompactButton("×", RemoveButtonWidth))
                            {
                                _presets.DeleteArrayElementAtIndex(index);
                                break;
                            }
                        }

                        DrawChoice("Unity Quality Level", qualityLevelName, _levelChoices[index], false);
                        targetFrameRate.intValue = EditorGUILayout.IntField("Target Frame Rate", targetFrameRate.intValue);
                        applyExpensiveChanges.boolValue =
                            EditorGUILayout.Toggle("Apply Expensive Changes", applyExpensiveChanges.boolValue);
                    }
                }

                if (EditorUiLayout.CompactButton("Add Preset", AddButtonWidth))
                {
                    int index = _presets.arraySize;
                    _presets.InsertArrayElementAtIndex(index);
                    SerializedProperty preset =
                        _presets.GetArrayElementAtIndex(index);
                    preset.FindPropertyRelative("id").stringValue =
                        CreateUniquePresetId();
                    preset.FindPropertyRelative("qualityLevelName").stringValue =
                        string.Empty;
                    preset.FindPropertyRelative("targetFrameRate").intValue = -1;
                    preset.FindPropertyRelative("applyExpensiveChanges")
                        .boolValue = true;
                }
            }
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
                if (string.Equals(id?.Trim(), candidate, StringComparison.OrdinalIgnoreCase))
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
                UpdateQualityNames(QualitySettings.names);
                serializedObject.Update();
                _snapshotDirty = true;
                EnsureSnapshots();
                QualityConfig config = (QualityConfig)target;
                config.Validate();
                for (int index = 0; index < config.Presets.Count; index++)
                {
                    if (!_levelChoices[index].HasUniqueSelection)
                    {
                        throw new InvalidOperationException(
                            $"Quality preset '{config.Presets[index].Id}' references a missing or ambiguous " +
                            $"Unity quality level '{config.Presets[index].QualityLevelName}'.");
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
