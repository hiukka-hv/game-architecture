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
        private static void DrawDraftRow()
        {
            EditorUiList.SelectableRow(
                EditorGUIUtility.TrTextContent("New Remote Value"),
                EditorGUIUtility.TrTextContent("Draft · Not saved"),
                null,
                true,
                false);
        }

        private void DrawEntryDraft(SerializedProperty entries)
        {
            using (EditorUiPage.Card("Create Remote Value"))
            {
                EditorGUI.BeginChangeCheck();
                DrawDetailHeading("Required Definition");
                _entryDraft.Key = EditorGUILayout.TextField(DraftLogicalKeyContent, _entryDraft.Key);
                _entryDraft.Type = (RemoteConfigValueType)EditorGUILayout.EnumPopup("Value Type", _entryDraft.Type);
                DrawDraftValue(_entryDraft);

                EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
                DrawDraftProviderKeys(_entryDraft);

                EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
                DrawDetailHeading("Notes (Optional)");
                EditorGUILayout.LabelField("Description");
                _entryDraft.Description = EditorGUILayout.TextArea(_entryDraft.Description, EditorUiStyles.WrappedTextArea, DescriptionOptions);
                if (EditorGUI.EndChangeCheck())
                {
                    _draftVersion++;
                    _validatedDraftVersion = -1;
                }

                bool isValid = TryValidateDraft(entries, out string reason);
                EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
                EditorGUILayout.HelpBox(
                    isValid
                        ? "Ready to create. Optional Variable output can be " +
                          "configured after the value is created."
                        : reason,
                    isValid ? MessageType.Info : MessageType.Warning);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (EditorUiLayout.CompactButton("Cancel", 96f))
                    {
                        CancelEntryCreation();
                        return;
                    }

                    using (new EditorGUI.DisabledScope(!isValid))
                    {
                        if (EditorUiLayout.CompactButton("Create", 96f, "Create this Remote Config value."))
                        {
                            CommitEntryDraft(entries);
                        }
                    }
                }
            }
        }

        private static void DrawDraftValue(RemoteValueDraft draft)
        {
            switch (draft.Type)
            {
                case RemoteConfigValueType.String:
                    draft.StringValue = EditorGUILayout.TextField("Default Value", draft.StringValue);
                    break;
                case RemoteConfigValueType.Boolean:
                    draft.BooleanValue = EditorGUILayout.Toggle("Default Value", draft.BooleanValue);
                    break;
                case RemoteConfigValueType.Integer:
                    draft.IntegerValue = EditorGUILayout.LongField(IntegerDefaultValueContent, draft.IntegerValue);
                    break;
                case RemoteConfigValueType.Number:
                    draft.NumberValue = EditorGUILayout.DoubleField("Default Value", draft.NumberValue);
                    break;
                case RemoteConfigValueType.Json:
                    EditorGUILayout.LabelField("Default JSON");
                    draft.JsonValue = EditorGUILayout.TextArea(draft.JsonValue, EditorUiStyles.WrappedTextArea, JsonOptions);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (EditorUiLayout.CompactButton(
                                "Validate",
                                EditorUiMetrics.StandardActionWidth,
                                "Validate this JSON value."))
                        {
                            ShowJsonValidation(draft.JsonValue);
                        }

                        if (EditorUiLayout.CompactButton(
                                "Format",
                                EditorUiMetrics.StandardActionWidth,
                                "Format this JSON value."))
                        {
                            try
                            {
                                draft.JsonValue = RemoteConfigValue
                                    .FromJson(draft.JsonValue)
                                    .GetJson();
                                GUI.FocusControl(null);
                            }
                            catch (Exception exception)
                            {
                                ShowInvalidJson(exception);
                            }
                        }
                    }
                    break;
                default:
                    EditorGUILayout.HelpBox(
                        $"Unsupported type '{draft.Type}'.",
                        MessageType.Error);
                    break;
            }
        }

        private static void DrawDraftProviderKeys(RemoteValueDraft draft)
        {
            DrawDetailHeading("Provider Key Mapping (Optional)");
            EditorGUILayout.HelpBox(
                "Logical Key is used by Game code, snapshots, and cache. " +
                "Provider keys are the names configured in Firebase or " +
                "another remote dashboard. Leave a platform key empty " +
                "when the provider uses the same Logical Key.",
                MessageType.None);
            draft.AndroidKeyOverride = EditorGUILayout.TextField("Android Provider Key", draft.AndroidKeyOverride);
            draft.IosKeyOverride = EditorGUILayout.TextField("iOS Provider Key", draft.IosKeyOverride);
            DrawProviderKeyPreview(draft.Key, draft.AndroidKeyOverride, draft.IosKeyOverride);
        }

        private bool TryValidateDraft(SerializedProperty entries, out string reason)
        {
            if (_validatedDraftVersion == _draftVersion &&
                _validatedDraftEntriesVersion == _entrySnapshotVersion)
            {
                reason = _draftValidationReason;
                return _draftIsValid;
            }

            _draftIsValid = ValidateDraft(entries, out _draftValidationReason);
            _validatedDraftVersion = _draftVersion;
            _validatedDraftEntriesVersion = _entrySnapshotVersion;
            reason = _draftValidationReason;
            return _draftIsValid;
        }

        private bool ValidateDraft(SerializedProperty entries, out string reason)
        {
            reason = string.Empty;
            RemoteValueDraft draft = _entryDraft;
            if (draft == null)
            {
                reason = "No Remote Value draft is active.";
                return false;
            }

            string logicalKey = NormalizeOptionalKey(draft.Key);
            if (string.IsNullOrEmpty(logicalKey))
            {
                reason = "Enter a Logical Key before creating the value.";
                return false;
            }

            try
            {
                _ = CreateDraftValue(draft);
            }
            catch (Exception exception)
            {
                reason = exception.Message;
                return false;
            }

            string androidKey = ResolveProviderKey(logicalKey, draft.AndroidKeyOverride);
            string iosKey = ResolveProviderKey(logicalKey, draft.IosKeyOverride);
            for (int index = 0; index < entries.arraySize; index++)
            {
                SerializedProperty entry =
                    entries.GetArrayElementAtIndex(index);
                string existingLogicalKey = NormalizeOptionalKey(entry.FindPropertyRelative("key").stringValue);
                if (string.Equals(logicalKey, existingLogicalKey, StringComparison.Ordinal))
                {
                    reason = $"Logical Key '{logicalKey}' already exists.";
                    return false;
                }

                string existingAndroidKey = ResolveProviderKey(
                    existingLogicalKey,
                    entry.FindPropertyRelative("androidKeyOverride")
                        .stringValue);
                if (string.Equals(androidKey, existingAndroidKey, StringComparison.Ordinal))
                {
                    reason = $"Android Provider Key '{androidKey}' is " +
                             "already used by another value.";
                    return false;
                }

                string existingIosKey = ResolveProviderKey(
                    existingLogicalKey,
                    entry.FindPropertyRelative("iosKeyOverride")
                        .stringValue);
                if (string.Equals(iosKey, existingIosKey, StringComparison.Ordinal))
                {
                    reason = $"iOS Provider Key '{iosKey}' is already " +
                             "used by another value.";
                    return false;
                }
            }

            return true;
        }

        private static RemoteConfigValue CreateDraftValue(RemoteValueDraft draft)
        {
            switch (draft.Type)
            {
                case RemoteConfigValueType.String:
                    return RemoteConfigValue.FromString(draft.StringValue);
                case RemoteConfigValueType.Boolean:
                    return RemoteConfigValue.FromBoolean(draft.BooleanValue);
                case RemoteConfigValueType.Integer:
                    return RemoteConfigValue.FromInteger(draft.IntegerValue);
                case RemoteConfigValueType.Number:
                    return RemoteConfigValue.FromNumber(draft.NumberValue);
                case RemoteConfigValueType.Json:
                    return RemoteConfigValue.FromJson(draft.JsonValue);
                default:
                    throw new InvalidOperationException(
                        $"Unsupported Remote Config value type " +
                        $"'{draft.Type}'.");
            }
        }

        private void BeginEntryCreation()
        {
            _entryDraft = new RemoteValueDraft();
            _draftVersion++;
            _validatedDraftVersion = -1;
            GUI.FocusControl(null);
        }

        private void CancelEntryCreation()
        {
            _entryDraft = null;
            _validatedDraftVersion = -1;
            GUI.FocusControl(null);
        }

        private void CommitEntryDraft(SerializedProperty entries)
        {
            if (_entryDraft == null ||
                !TryValidateDraft(entries, out _))
            {
                return;
            }

            int index = entries.arraySize;
            entries.InsertArrayElementAtIndex(index);
            SerializedProperty entry = entries.GetArrayElementAtIndex(index);
            entry.FindPropertyRelative("key").stringValue =
                _entryDraft.Key.Trim();
            entry.FindPropertyRelative("androidKeyOverride").stringValue =
                NormalizeOptionalKey(_entryDraft.AndroidKeyOverride);
            entry.FindPropertyRelative("iosKeyOverride").stringValue =
                NormalizeOptionalKey(_entryDraft.IosKeyOverride);
            entry.FindPropertyRelative("type").enumValueIndex =
                (int)_entryDraft.Type;
            entry.FindPropertyRelative("stringValue").stringValue =
                _entryDraft.StringValue ?? string.Empty;
            entry.FindPropertyRelative("booleanValue").boolValue =
                _entryDraft.BooleanValue;
            entry.FindPropertyRelative("integerValue").longValue =
                _entryDraft.IntegerValue;
            entry.FindPropertyRelative("numberValue").doubleValue =
                _entryDraft.NumberValue;
            entry.FindPropertyRelative("jsonValue").stringValue =
                _entryDraft.JsonValue ?? "{}";
            entry.FindPropertyRelative("description").stringValue =
                _entryDraft.Description ?? string.Empty;
            entry.FindPropertyRelative("outputVariable")
                .objectReferenceValue = null;
            entry.FindPropertyRelative("writeToVariable").boolValue = false;
            entry.FindPropertyRelative("serializationVersion").intValue = 1;
            _selectedEntryIndex = index;
            _entryDraft = null;
            if (_entryList != null)
            {
                _entryList.index = index;
            }
            GUI.FocusControl(null);
        }

        private sealed class RemoteValueDraft
        {
            public string Key = string.Empty;
            public string AndroidKeyOverride = string.Empty;
            public string IosKeyOverride = string.Empty;
            public RemoteConfigValueType Type = RemoteConfigValueType.String;
            public string StringValue = string.Empty;
            public bool BooleanValue;
            public long IntegerValue;
            public double NumberValue;
            public string JsonValue = "{}";
            public string Description = string.Empty;
        }
    }
}
