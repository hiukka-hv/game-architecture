using System;
using System.IO;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Systems.RemoteConfig;

namespace UnityArchitect.Platforms.Unity.RemoteConfig.Editor
{
    public sealed partial class RemoteConfigManagerWindow : EditorWindow
    {
        private void DrawSelectedEntry(SerializedProperty entries)
        {
            using (EditorUiPage.Card(null, SelectedDetailOptions))
            {
                if (_entryDraft != null)
                {
                    DrawEntryDraft(entries);
                    return;
                }

                if (_selectedEntryIndex < 0 ||
                    _selectedEntryIndex >= entries.arraySize)
                {
                    EditorUiPage.Hint("Select a remote value or add a new one.");
                    return;
                }

                SerializedProperty entry =
                    entries.GetArrayElementAtIndex(_selectedEntryIndex);
                string key = entry.FindPropertyRelative("key").stringValue;
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(
                        string.IsNullOrWhiteSpace(key)
                            ? $"Untitled Value {_selectedEntryIndex + 1}"
                            : key.Trim(),
                        EditorStyles.boldLabel);
                    if (GUILayout.Button("Remove", RemoveButtonOptions))
                    {
                        string displayKey = string.IsNullOrWhiteSpace(key)
                            ? $"Untitled Value {_selectedEntryIndex + 1}"
                            : key.Trim();
                        if (EditorUtility.DisplayDialog(
                                "Remove Remote Value",
                                $"Remove '{displayKey}' from " +
                                $"'{_selected.name}'?",
                                "Remove",
                                "Cancel"))
                        {
                            entries.DeleteArrayElementAtIndex(_selectedEntryIndex);
                            _selectedEntryIndex = Mathf.Min(_selectedEntryIndex, entries.arraySize - 1);
                            if (_entryList != null)
                            {
                                _entryList.index =
                                    _selectedEntryIndex;
                            }
                        }
                        return;
                    }
                }

                DrawDetailHeading("Value");
                EditorGUILayout.PropertyField(entry.FindPropertyRelative("key"), LogicalKeyContent);
                SerializedProperty type =
                    entry.FindPropertyRelative("type");
                EditorGUILayout.PropertyField(type, ValueTypeContent);
                DrawTypedValue(entry, type.enumValueIndex);

                EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
                DrawPlatformKeys(entry);

                EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
                DrawDetailHeading("Variable Output");
                DrawVariableOutput(entry);

                EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
                DrawDetailHeading("Notes");
                EditorGUILayout.LabelField("Description");
                SerializedProperty description =
                    entry.FindPropertyRelative("description");
                description.stringValue = EditorGUILayout.TextArea(description.stringValue, EditorUiStyles.WrappedTextArea, DescriptionOptions);
            }
        }

        private static void DrawDetailHeading(string label)
        {
            EditorGUILayout.LabelField(label, EditorStyles.miniBoldLabel);
        }

        private void DrawPlatformKeys(SerializedProperty entry)
        {
            _showPlatformKeys = EditorGUILayout.Foldout(_showPlatformKeys, "Provider Key Mapping (Optional)", true);
            if (!_showPlatformKeys)
            {
                return;
            }

            EditorGUI.indentLevel++;
            EditorGUILayout.HelpBox(
                "Logical Key is used by Game code, snapshots, and cache. " +
                "Provider keys are the names configured in Firebase or " +
                "another remote dashboard. Leave a platform key empty " +
                "when the provider uses the same Logical Key.",
                MessageType.None);
            EditorGUILayout.PropertyField(entry.FindPropertyRelative("androidKeyOverride"), AndroidProviderKeyContent);
            EditorGUILayout.PropertyField(entry.FindPropertyRelative("iosKeyOverride"), IosProviderKeyContent);
            DrawProviderKeyPreview(
                entry.FindPropertyRelative("key").stringValue,
                entry.FindPropertyRelative("androidKeyOverride")
                    .stringValue,
                entry.FindPropertyRelative("iosKeyOverride").stringValue);
            EditorGUI.indentLevel--;
        }

        private static void DrawProviderKeyPreview(string logicalKey, string androidKeyOverride, string iosKeyOverride)
        {
            string normalizedLogicalKey = NormalizeOptionalKey(logicalKey);
            string logicalDisplay = string.IsNullOrEmpty(normalizedLogicalKey)
                ? "(enter a Logical Key)"
                : normalizedLogicalKey;
            string androidDisplay = string.IsNullOrEmpty(normalizedLogicalKey)
                ? logicalDisplay
                : ResolveProviderKey(normalizedLogicalKey, androidKeyOverride);
            string iosDisplay = string.IsNullOrEmpty(normalizedLogicalKey)
                ? logicalDisplay
                : ResolveProviderKey(normalizedLogicalKey, iosKeyOverride);
            if (string.IsNullOrWhiteSpace(androidKeyOverride) &&
                !string.IsNullOrEmpty(normalizedLogicalKey))
            {
                androidDisplay += "  (same as Logical Key)";
            }
            if (string.IsNullOrWhiteSpace(iosKeyOverride) &&
                !string.IsNullOrEmpty(normalizedLogicalKey))
            {
                iosDisplay += "  (same as Logical Key)";
            }
            using (EditorUiPage.Card())
            {
                EditorGUILayout.LabelField("Resolved Mapping", EditorStyles.miniBoldLabel);
                EditorGUILayout.LabelField("Game code / cache", logicalDisplay);
                EditorGUILayout.LabelField("Android provider", androidDisplay);
                EditorGUILayout.LabelField("iOS provider", iosDisplay);
            }
        }

        private static string ResolveProviderKey(string logicalKey, string overrideKey)
        {
            string normalizedOverride = NormalizeOptionalKey(overrideKey);
            return string.IsNullOrEmpty(normalizedOverride)
                ? NormalizeOptionalKey(logicalKey)
                : normalizedOverride;
        }

        private static string NormalizeOptionalKey(string key)
        {
            return string.IsNullOrWhiteSpace(key)
                ? string.Empty
                : key.Trim();
        }

        private void DrawVariableOutput(SerializedProperty entry)
        {
            SerializedProperty enabled =
                entry.FindPropertyRelative("writeToVariable");
            SerializedProperty output =
                entry.FindPropertyRelative("outputVariable");
            EditorGUILayout.PropertyField(enabled, WriteToVariableContent);

            using (new EditorGUI.DisabledScope(!enabled.boolValue))
            {
                EditorGUILayout.PropertyField(output, OutputVariableContent);
            }

            if (!enabled.boolValue && output.objectReferenceValue != null)
            {
                EditorGUILayout.LabelField(
                    "The assigned Variable is preserved but will not be " +
                    "written while output is disabled.",
                    EditorStyles.miniLabel);
            }
        }

        private static void DrawTypedValue(SerializedProperty entry, int typeIndex)
        {
            RemoteConfigValueType type =
                (RemoteConfigValueType)typeIndex;
            switch (type)
            {
                case RemoteConfigValueType.String:
                    EditorGUILayout.PropertyField(entry.FindPropertyRelative("stringValue"), DefaultValueContent);
                    break;
                case RemoteConfigValueType.Boolean:
                    EditorGUILayout.PropertyField(entry.FindPropertyRelative("booleanValue"), DefaultValueContent);
                    break;
                case RemoteConfigValueType.Integer:
                    EditorGUILayout.PropertyField(
                        entry.FindPropertyRelative("integerValue"),
                        IntegerDefaultValueContent);
                    break;
                case RemoteConfigValueType.Number:
                    EditorGUILayout.PropertyField(entry.FindPropertyRelative("numberValue"), DefaultValueContent);
                    break;
                case RemoteConfigValueType.Json:
                    DrawJsonValue(entry.FindPropertyRelative("jsonValue"));
                    break;
                default:
                    EditorGUILayout.HelpBox(
                        $"Unsupported type '{type}'.",
                        MessageType.Error);
                    break;
            }
        }

        private static void DrawJsonValue(SerializedProperty json)
        {
            EditorGUILayout.LabelField("Default JSON");
            json.stringValue = EditorGUILayout.TextArea(json.stringValue, EditorUiStyles.WrappedTextArea, JsonOptions);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (EditorUiLayout.CompactButton(
                        "Validate",
                        EditorUiMetrics.StandardActionWidth,
                        "Validate this JSON value."))
                {
                    ShowJsonValidation(json.stringValue);
                }

                if (EditorUiLayout.CompactButton(
                        "Format",
                        EditorUiMetrics.StandardActionWidth,
                        "Format this JSON value."))
                {
                    try
                    {
                        json.stringValue = RemoteConfigValue
                            .FromJson(json.stringValue)
                            .GetJson();
                        GUI.FocusControl(null);
                    }
                    catch (Exception exception)
                    {
                        ShowInvalidJson(exception);
                    }
                }
            }
        }

        private static void ShowJsonValidation(string json)
        {
            try
            {
                _ = RemoteConfigValue.FromJson(json);
                EditorUtility.DisplayDialog("Remote Config JSON", "The JSON value is valid.", "OK");
            }
            catch (Exception exception)
            {
                ShowInvalidJson(exception);
            }
        }

        private static void ShowInvalidJson(Exception exception)
        {
            EditorUtility.DisplayDialog("Invalid Remote Config JSON", exception.Message, "OK");
        }
    }
}
