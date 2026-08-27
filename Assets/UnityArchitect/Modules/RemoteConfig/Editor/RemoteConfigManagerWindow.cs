using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Systems.RemoteConfig;

namespace UnityArchitect.Platforms.Unity.RemoteConfig.Editor
{
    public sealed class RemoteConfigManagerWindow : EditorWindow
    {
        private const string MenuPath =
            "Tools/Unity Architect/Remote Config/Remote Config Manager";

        private readonly List<RemoteConfigConfig> _configs =
            new List<RemoteConfigConfig>();
        private readonly List<Type> _providerTypes = new List<Type>();
        private string[] _providerLabels = Array.Empty<string>();

        private RemoteConfigConfig _selected;
        private SerializedObject _serializedConfig;
        private Vector2 _scroll;
        private Vector2 _entryListScroll;
        private string _filter = string.Empty;
        private string _validationMessage = string.Empty;
        private MessageType _validationType = MessageType.None;
        private int _selectedEntryIndex = -1;
        private int _selectedDirtyCount;
        private RemoteValueDraft _entryDraft;
        private ReorderableList _entryList;
        private bool _showProviderAndCache;
        private bool _showPlatformKeys;
        private bool _refreshScheduled;

        [MenuItem(MenuPath)]
        public static void Open()
        {
            RemoteConfigManagerWindow window =
                GetWindow<RemoteConfigManagerWindow>();
            window.titleContent = new GUIContent("Remote Config Manager");
            window.minSize = new Vector2(700f, 520f);
            window.Show();
        }

        public static void Open(RemoteConfigConfig config)
        {
            Open(config, null, false);
        }

        internal static void Open(
            RemoteConfigConfig config,
            int entryIndex)
        {
            Open(config, entryIndex, false);
        }

        internal static void OpenForCreation(RemoteConfigConfig config)
        {
            Open(config, null, true);
        }

        private static void Open(
            RemoteConfigConfig config,
            int? entryIndex,
            bool beginCreation)
        {
            RemoteConfigManagerWindow window =
                GetWindow<RemoteConfigManagerWindow>();
            window.titleContent = new GUIContent("Remote Config Manager");
            window.minSize = new Vector2(700f, 520f);
            window.RefreshConfigs();
            window.Select(config);
            if (entryIndex.HasValue && config != null)
            {
                window._selectedEntryIndex = Mathf.Clamp(
                    entryIndex.Value,
                    0,
                    Mathf.Max(0, config.Entries.Count - 1));
                if (window._entryList != null)
                {
                    window._entryList.index =
                        window._selectedEntryIndex;
                }
            }
            if (beginCreation && config != null)
            {
                window.BeginEntryCreation();
            }
            window.Show();
            window.Focus();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Remote Config Manager");
            minSize = new Vector2(700f, 520f);
            EditorApplication.projectChanged += ScheduleRefresh;
            RefreshConfigs();
        }

        private void OnDisable()
        {
            EditorApplication.projectChanged -= ScheduleRefresh;
            EditorApplication.delayCall -= RefreshAfterProjectChange;
            _refreshScheduled = false;
        }

        private void OnInspectorUpdate()
        {
            if (_selected == null || _serializedConfig == null)
            {
                return;
            }

            int dirtyCount = EditorUtility.GetDirtyCount(_selected);
            if (dirtyCount == _selectedDirtyCount)
            {
                return;
            }

            _selectedDirtyCount = dirtyCount;
            _serializedConfig.Update();
            ValidateSelected();
            Repaint();
        }

        private void OnGUI()
        {
            DrawHeader();
            DrawConfigurationSelection();
            if (_selected == null || _serializedConfig == null)
            {
                EditorGUILayout.HelpBox(
                    "Create or select a Remote Config asset. Each " +
                    "remote value owns its logical key, typed local " +
                    "fallback, optional platform key overrides, and " +
                    "optional Variable output.",
                    MessageType.Info);
                return;
            }

            _serializedConfig.Update();
            bool locked = IsEditorBusy();

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            using (new EditorGUI.DisabledScope(locked))
            {
                SerializedProperty entries =
                    _serializedConfig.FindProperty("entries");
                DrawSetupSummary(entries);
                DrawRemoteValues(entries);
                DrawProviderAndCache();
            }
            EditorGUILayout.EndScrollView();

            if (_serializedConfig.ApplyModifiedProperties())
            {
                EditorUtility.SetDirty(_selected);
                CaptureSelectedDirtyCount();
                ValidateSelected();
                RemoteConfigKeyCache.Invalidate();
            }

            DrawValidation();
            if (locked)
            {
                EditorGUILayout.HelpBox(
                    "Remote Config authoring is disabled while Unity is " +
                    "playing, compiling, or updating assets.",
                    MessageType.Info);
            }
        }

        private static void DrawHeader()
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField(
                "Unity Architect Remote Config",
                EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Values resolve in this order: typed local fallback, an " +
                "optional valid last-known cache, then a valid provider " +
                "payload. Game code " +
                "and cache always use the logical key; Android and iOS " +
                "overrides affect only the provider boundary.",
                MessageType.Info);
        }

        private void DrawConfigurationSelection()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("Asset", GUILayout.Width(38f));
                EditorGUI.BeginChangeCheck();
                RemoteConfigConfig selected =
                    (RemoteConfigConfig)EditorGUILayout.ObjectField(
                        _selected,
                        typeof(RemoteConfigConfig),
                        false);
                if (EditorGUI.EndChangeCheck())
                {
                    Select(selected);
                }

                using (new EditorGUI.DisabledScope(IsEditorBusy()))
                {
                    if (GUILayout.Button(
                            "Create Asset",
                            EditorStyles.toolbarButton,
                            GUILayout.Width(76f)))
                    {
                        CreateConfig();
                    }
                }

                using (new EditorGUI.DisabledScope(_selected == null))
                {
                    if (GUILayout.Button(
                            "Ping",
                            EditorStyles.toolbarButton,
                            GUILayout.Width(44f)))
                    {
                        Selection.activeObject = _selected;
                        EditorGUIUtility.PingObject(_selected);
                    }
                }

                if (GUILayout.Button(
                        "Refresh",
                        EditorStyles.toolbarButton,
                        GUILayout.Width(58f)))
                {
                    RefreshConfigs();
                }
            }
        }

        private void DrawSetupSummary(SerializedProperty entries)
        {
            int platformOverrideCount = 0;
            int outputCount = 0;
            for (int index = 0; index < entries.arraySize; index++)
            {
                SerializedProperty entry =
                    entries.GetArrayElementAtIndex(index);
                if (!string.IsNullOrWhiteSpace(
                        entry.FindPropertyRelative("androidKeyOverride")
                            .stringValue) ||
                    !string.IsNullOrWhiteSpace(
                        entry.FindPropertyRelative("iosKeyOverride")
                            .stringValue))
                {
                    platformOverrideCount++;
                }
                if (entry.FindPropertyRelative("writeToVariable").boolValue)
                {
                    outputCount++;
                }
            }

            SerializedProperty source =
                _serializedConfig.FindProperty("source");
            string providerName = source.objectReferenceValue == null
                ? _serializedConfig.FindProperty("isCacheDisabled").boolValue
                    ? "Local fallback"
                    : "Local fallback + cache"
                : source.objectReferenceValue.name;
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    "Setup",
                    EditorStyles.boldLabel,
                    GUILayout.Width(44f));
                EditorGUILayout.LabelField(
                    $"{entries.arraySize} value(s)  ·  " +
                    $"{outputCount} Variable output(s)  ·  " +
                    $"{platformOverrideCount} platform override(s)",
                    EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                EditorGUILayout.LabelField(
                    providerName,
                    EditorStyles.miniLabel,
                    GUILayout.MaxWidth(210f));
            }
        }

        private void DrawRemoteValues(SerializedProperty entries)
        {
            EditorGUILayout.Space(6f);
            using (new EditorGUILayout.HorizontalScope())
            {
                DrawRemoteValueList(entries);
                GUILayout.Space(6f);
                DrawSelectedEntry(entries);
            }
        }

        private void DrawRemoteValueList(SerializedProperty entries)
        {
            using (new EditorGUILayout.VerticalScope(
                       EditorStyles.helpBox,
                       GUILayout.Width(270f),
                       GUILayout.MinHeight(290f),
                       GUILayout.ExpandHeight(true)))
            {
                EditorGUILayout.LabelField(
                    $"Remote Values ({entries.arraySize})",
                    EditorStyles.boldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    _filter = EditorGUILayout.TextField(
                        GUIContent.none,
                        _filter,
                        EditorStyles.toolbarSearchField);
                    using (new EditorGUI.DisabledScope(
                               string.IsNullOrEmpty(_filter)))
                    {
                        if (GUILayout.Button(
                                "Clear",
                                EditorStyles.toolbarButton,
                                GUILayout.Width(46f)))
                        {
                            _filter = string.Empty;
                            GUI.FocusControl(null);
                        }
                    }
                }

                bool isFiltering =
                    !string.IsNullOrWhiteSpace(_filter);
                _entryListScroll = EditorGUILayout.BeginScrollView(
                    _entryListScroll);
                bool anyVisible = false;
                if (_entryDraft != null || isFiltering)
                {
                    if (_entryDraft != null)
                    {
                        DrawDraftRow();
                        anyVisible = true;
                    }
                    for (int index = 0; index < entries.arraySize; index++)
                    {
                        SerializedProperty entry =
                            entries.GetArrayElementAtIndex(index);
                        string key = entry.FindPropertyRelative("key")
                            .stringValue;
                        string description = entry
                            .FindPropertyRelative("description").stringValue;
                        if (!MatchesFilter(key, description))
                        {
                            continue;
                        }

                        anyVisible = true;
                        DrawEntryRow(entry, index);
                    }
                }
                else if (_entryList != null)
                {
                    _entryList.DoLayoutList();
                    anyVisible = entries.arraySize > 0;
                }

                if (!anyVisible)
                {
                    EditorGUILayout.HelpBox(
                        entries.arraySize == 0
                            ? "No remote values have been declared."
                            : "No remote values match the search.",
                        MessageType.None);
                }
                EditorGUILayout.EndScrollView();

                if (isFiltering && entries.arraySize > 1)
                {
                    EditorGUILayout.LabelField(
                        "Clear search to drag and reorder values.",
                        EditorStyles.miniLabel);
                }

                using (new EditorGUI.DisabledScope(_entryDraft != null))
                {
                    if (GUILayout.Button(
                            "+ Add Remote Value",
                            GUILayout.Height(28f)))
                    {
                        BeginEntryCreation();
                    }
                }
            }
        }

        private static void DrawDraftRow()
        {
            const float rowHeight = 44f;
            Rect row = GUILayoutUtility.GetRect(
                0f,
                rowHeight,
                GUILayout.ExpandWidth(true));
            row.width = Mathf.Max(0f, row.width - 2f);
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            GUI.Box(row, GUIContent.none, EditorStyles.helpBox);
            Color selection = EditorGUIUtility.isProSkin
                ? new Color(0.20f, 0.48f, 0.78f, 0.45f)
                : new Color(0.18f, 0.45f, 0.82f, 0.28f);
            EditorGUI.DrawRect(
                new Rect(
                    row.x + 1f,
                    row.y + 1f,
                    row.width - 2f,
                    row.height - 2f),
                selection);
            EditorGUI.DrawRect(
                new Rect(
                    row.x + 1f,
                    row.y + 1f,
                    3f,
                    row.height - 2f),
                new Color(0.20f, 0.58f, 0.95f, 1f));
            Rect keyRect = new Rect(
                row.x + 10f,
                row.y + 4f,
                row.width - 18f,
                EditorGUIUtility.singleLineHeight);
            GUI.Label(keyRect, "New Remote Value", EditorStyles.boldLabel);
            Rect summaryRect = new Rect(
                keyRect.x,
                row.y + 22f,
                keyRect.width,
                EditorGUIUtility.singleLineHeight);
            GUI.Label(
                summaryRect,
                "Draft  ·  Not saved",
                EditorStyles.miniLabel);
        }

        private void DrawEntryRow(
            SerializedProperty entry,
            int index)
        {
            string key = entry.FindPropertyRelative("key").stringValue;
            RemoteConfigValueType type = (RemoteConfigValueType)entry
                .FindPropertyRelative("type").enumValueIndex;
            bool hasPlatformOverride =
                !string.IsNullOrWhiteSpace(
                    entry.FindPropertyRelative("androidKeyOverride")
                        .stringValue) ||
                !string.IsNullOrWhiteSpace(
                    entry.FindPropertyRelative("iosKeyOverride")
                        .stringValue);
            bool writesToVariable = entry
                .FindPropertyRelative("writeToVariable").boolValue;
            string label = string.IsNullOrWhiteSpace(key)
                ? $"Untitled Value {index + 1}"
                : key.Trim();
            string summary = writesToVariable
                ? $"{type}  ·  Variable output"
                : $"{type}  ·  Direct access";
            if (hasPlatformOverride)
            {
                summary += "  ·  Platform keys";
            }

            const float rowHeight = 44f;
            Rect row = GUILayoutUtility.GetRect(
                0f,
                rowHeight,
                GUILayout.ExpandWidth(true));
            row.width = Mathf.Max(0f, row.width - 2f);
            bool selected = index == _selectedEntryIndex;
            if (Event.current.type == EventType.Repaint)
            {
                GUI.Box(row, GUIContent.none, EditorStyles.helpBox);
                if (selected)
                {
                    Color selection = EditorGUIUtility.isProSkin
                        ? new Color(0.20f, 0.48f, 0.78f, 0.45f)
                        : new Color(0.18f, 0.45f, 0.82f, 0.28f);
                    EditorGUI.DrawRect(
                        new Rect(
                            row.x + 1f,
                            row.y + 1f,
                            row.width - 2f,
                            row.height - 2f),
                        selection);
                    EditorGUI.DrawRect(
                        new Rect(
                            row.x + 1f,
                            row.y + 1f,
                            3f,
                            row.height - 2f),
                        new Color(0.20f, 0.58f, 0.95f, 1f));
                }

                Rect keyRect = new Rect(
                    row.x + 10f,
                    row.y + 4f,
                    row.width - 18f,
                    EditorGUIUtility.singleLineHeight);
                GUI.Label(keyRect, label, EditorStyles.boldLabel);
                Rect summaryRect = new Rect(
                    keyRect.x,
                    row.y + 22f,
                    keyRect.width,
                    EditorGUIUtility.singleLineHeight);
                GUI.Label(
                    summaryRect,
                    new GUIContent(summary, summary),
                    EditorStyles.miniLabel);
            }

            if (_entryDraft == null)
            {
                EditorGUIUtility.AddCursorRect(row, MouseCursor.Link);
                if (GUI.Button(row, GUIContent.none, GUIStyle.none))
                {
                    _selectedEntryIndex = index;
                    if (_entryList != null)
                    {
                        _entryList.index = index;
                    }
                    GUI.FocusControl(null);
                }
            }
        }

        private void DrawReorderableEntryRow(
            Rect row,
            int index,
            bool isActive,
            bool isFocused)
        {
            if (_entryList == null ||
                index < 0 ||
                index >= _entryList.serializedProperty.arraySize)
            {
                return;
            }

            SerializedProperty entry = _entryList.serializedProperty
                .GetArrayElementAtIndex(index);
            string key = entry.FindPropertyRelative("key").stringValue;
            RemoteConfigValueType type = (RemoteConfigValueType)entry
                .FindPropertyRelative("type").enumValueIndex;
            bool writesToVariable = entry
                .FindPropertyRelative("writeToVariable").boolValue;
            bool hasPlatformOverride =
                !string.IsNullOrWhiteSpace(
                    entry.FindPropertyRelative("androidKeyOverride")
                        .stringValue) ||
                !string.IsNullOrWhiteSpace(
                    entry.FindPropertyRelative("iosKeyOverride")
                        .stringValue);
            string label = string.IsNullOrWhiteSpace(key)
                ? $"Untitled Value {index + 1}"
                : key.Trim();
            string summary = writesToVariable
                ? $"{type}  ·  Variable output"
                : $"{type}  ·  Direct access";
            if (hasPlatformOverride)
            {
                summary += "  ·  Platform keys";
            }

            Rect keyRect = new Rect(
                row.x + 4f,
                row.y + 2f,
                row.width - 6f,
                EditorGUIUtility.singleLineHeight);
            EditorGUI.LabelField(keyRect, label, EditorStyles.boldLabel);
            Rect summaryRect = new Rect(
                keyRect.x,
                row.y + 20f,
                keyRect.width,
                EditorGUIUtility.singleLineHeight);
            EditorGUI.LabelField(
                summaryRect,
                new GUIContent(summary, summary),
                EditorStyles.miniLabel);
        }

        private void DrawSelectedEntry(SerializedProperty entries)
        {
            using (new EditorGUILayout.VerticalScope(
                       EditorStyles.helpBox,
                       GUILayout.ExpandWidth(true),
                       GUILayout.MinHeight(290f),
                       GUILayout.ExpandHeight(true)))
            {
                if (_entryDraft != null)
                {
                    DrawEntryDraft(entries);
                    return;
                }

                if (_selectedEntryIndex < 0 ||
                    _selectedEntryIndex >= entries.arraySize)
                {
                    EditorGUILayout.HelpBox(
                        "Select a remote value or add a new one.",
                        MessageType.Info);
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
                    if (GUILayout.Button(
                            "Remove",
                            GUILayout.Width(70f)))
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
                            entries.DeleteArrayElementAtIndex(
                                _selectedEntryIndex);
                            _selectedEntryIndex = Mathf.Min(
                                _selectedEntryIndex,
                                entries.arraySize - 1);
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
                EditorGUILayout.PropertyField(
                    entry.FindPropertyRelative("key"),
                    new GUIContent(
                        "Logical Key",
                        "Stable key used by Game code, pickers, snapshots, " +
                        "and cache."));
                SerializedProperty type =
                    entry.FindPropertyRelative("type");
                EditorGUILayout.PropertyField(
                    type,
                    new GUIContent("Value Type"));
                DrawTypedValue(
                    entry,
                    type.enumValueIndex);

                EditorGUILayout.Space(6f);
                DrawPlatformKeys(entry);

                EditorGUILayout.Space(6f);
                DrawDetailHeading("Variable Output");
                DrawVariableOutput(entry);

                EditorGUILayout.Space(6f);
                DrawDetailHeading("Notes");
                EditorGUILayout.LabelField("Description");
                SerializedProperty description =
                    entry.FindPropertyRelative("description");
                description.stringValue = EditorGUILayout.TextArea(
                    description.stringValue,
                    GUILayout.Height(54f));
            }
        }

        private void DrawEntryDraft(SerializedProperty entries)
        {
            EditorGUILayout.LabelField(
                "Create Remote Value",
                EditorStyles.boldLabel);

            DrawDetailHeading("Required Definition");
            _entryDraft.Key = EditorGUILayout.TextField(
                new GUIContent(
                    "Logical Key",
                    "Stable key used by Game code, snapshots, and cache."),
                _entryDraft.Key);
            _entryDraft.Type = (RemoteConfigValueType)EditorGUILayout.EnumPopup(
                "Value Type",
                _entryDraft.Type);
            DrawDraftValue(_entryDraft);

            EditorGUILayout.Space(6f);
            DrawDraftProviderKeys(_entryDraft);

            EditorGUILayout.Space(6f);
            DrawDetailHeading("Notes (Optional)");
            EditorGUILayout.LabelField("Description");
            _entryDraft.Description = EditorGUILayout.TextArea(
                _entryDraft.Description,
                GUILayout.Height(54f));

            bool isValid = TryValidateDraft(entries, out string reason);
            EditorGUILayout.Space(6f);
            EditorGUILayout.HelpBox(
                isValid
                    ? "Ready to create. Optional Variable output can be " +
                      "configured after the value is created."
                    : reason,
                isValid ? MessageType.Info : MessageType.Warning);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Cancel", GUILayout.Height(30f)))
                {
                    CancelEntryCreation();
                    return;
                }

                using (new EditorGUI.DisabledScope(!isValid))
                {
                    if (GUILayout.Button(
                            "Confirm Create",
                            GUILayout.Height(30f)))
                    {
                        CommitEntryDraft(entries);
                    }
                }
            }

        }

        private static void DrawDraftValue(RemoteValueDraft draft)
        {
            switch (draft.Type)
            {
                case RemoteConfigValueType.String:
                    draft.StringValue = EditorGUILayout.TextField(
                        "Default Value",
                        draft.StringValue);
                    break;
                case RemoteConfigValueType.Boolean:
                    draft.BooleanValue = EditorGUILayout.Toggle(
                        "Default Value",
                        draft.BooleanValue);
                    break;
                case RemoteConfigValueType.Integer:
                    draft.IntegerValue = EditorGUILayout.LongField(
                        new GUIContent(
                            "Default Value",
                            "Stored as an integer locally and mapped to " +
                            "Firebase Number."),
                        draft.IntegerValue);
                    break;
                case RemoteConfigValueType.Number:
                    draft.NumberValue = EditorGUILayout.DoubleField(
                        "Default Value",
                        draft.NumberValue);
                    break;
                case RemoteConfigValueType.Json:
                    EditorGUILayout.LabelField("Default JSON");
                    draft.JsonValue = EditorGUILayout.TextArea(
                        draft.JsonValue,
                        GUILayout.Height(82f));
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("Validate JSON"))
                        {
                            ShowJsonValidation(draft.JsonValue);
                        }

                        if (GUILayout.Button("Format JSON"))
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
            draft.AndroidKeyOverride = EditorGUILayout.TextField(
                "Android Provider Key",
                draft.AndroidKeyOverride);
            draft.IosKeyOverride = EditorGUILayout.TextField(
                "iOS Provider Key",
                draft.IosKeyOverride);
            DrawProviderKeyPreview(
                draft.Key,
                draft.AndroidKeyOverride,
                draft.IosKeyOverride);
        }

        private bool TryValidateDraft(
            SerializedProperty entries,
            out string reason)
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

            string androidKey = ResolveProviderKey(
                logicalKey,
                draft.AndroidKeyOverride);
            string iosKey = ResolveProviderKey(
                logicalKey,
                draft.IosKeyOverride);
            for (int index = 0; index < entries.arraySize; index++)
            {
                SerializedProperty entry =
                    entries.GetArrayElementAtIndex(index);
                string existingLogicalKey = NormalizeOptionalKey(
                    entry.FindPropertyRelative("key").stringValue);
                if (string.Equals(
                        logicalKey,
                        existingLogicalKey,
                        StringComparison.Ordinal))
                {
                    reason = $"Logical Key '{logicalKey}' already exists.";
                    return false;
                }

                string existingAndroidKey = ResolveProviderKey(
                    existingLogicalKey,
                    entry.FindPropertyRelative("androidKeyOverride")
                        .stringValue);
                if (string.Equals(
                        androidKey,
                        existingAndroidKey,
                        StringComparison.Ordinal))
                {
                    reason = $"Android Provider Key '{androidKey}' is " +
                             "already used by another value.";
                    return false;
                }

                string existingIosKey = ResolveProviderKey(
                    existingLogicalKey,
                    entry.FindPropertyRelative("iosKeyOverride")
                        .stringValue);
                if (string.Equals(
                        iosKey,
                        existingIosKey,
                        StringComparison.Ordinal))
                {
                    reason = $"iOS Provider Key '{iosKey}' is already " +
                             "used by another value.";
                    return false;
                }
            }

            return true;
        }

        private static RemoteConfigValue CreateDraftValue(
            RemoteValueDraft draft)
        {
            switch (draft.Type)
            {
                case RemoteConfigValueType.String:
                    return RemoteConfigValue.FromString(draft.StringValue);
                case RemoteConfigValueType.Boolean:
                    return RemoteConfigValue.FromBoolean(
                        draft.BooleanValue);
                case RemoteConfigValueType.Integer:
                    return RemoteConfigValue.FromInteger(
                        draft.IntegerValue);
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

        private static void DrawDetailHeading(string label)
        {
            EditorGUILayout.LabelField(label, EditorStyles.miniBoldLabel);
        }

        private void DrawPlatformKeys(SerializedProperty entry)
        {
            _showPlatformKeys = EditorGUILayout.Foldout(
                _showPlatformKeys,
                "Provider Key Mapping (Optional)",
                true);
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
            EditorGUILayout.PropertyField(
                entry.FindPropertyRelative("androidKeyOverride"),
                new GUIContent("Android Provider Key"));
            EditorGUILayout.PropertyField(
                entry.FindPropertyRelative("iosKeyOverride"),
                new GUIContent("iOS Provider Key"));
            DrawProviderKeyPreview(
                entry.FindPropertyRelative("key").stringValue,
                entry.FindPropertyRelative("androidKeyOverride")
                    .stringValue,
                entry.FindPropertyRelative("iosKeyOverride").stringValue);
            EditorGUI.indentLevel--;
        }

        private static void DrawProviderKeyPreview(
            string logicalKey,
            string androidKeyOverride,
            string iosKeyOverride)
        {
            string normalizedLogicalKey = NormalizeOptionalKey(logicalKey);
            string logicalDisplay = string.IsNullOrEmpty(
                normalizedLogicalKey)
                ? "(enter a Logical Key)"
                : normalizedLogicalKey;
            string androidDisplay = string.IsNullOrEmpty(
                normalizedLogicalKey)
                ? logicalDisplay
                : ResolveProviderKey(
                    normalizedLogicalKey,
                    androidKeyOverride);
            string iosDisplay = string.IsNullOrEmpty(normalizedLogicalKey)
                ? logicalDisplay
                : ResolveProviderKey(
                    normalizedLogicalKey,
                    iosKeyOverride);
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
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    "Resolved Mapping",
                    EditorStyles.miniBoldLabel);
                EditorGUILayout.LabelField(
                    "Game code / cache",
                    logicalDisplay);
                EditorGUILayout.LabelField(
                    "Android provider",
                    androidDisplay);
                EditorGUILayout.LabelField(
                    "iOS provider",
                    iosDisplay);
            }
        }

        private static string ResolveProviderKey(
            string logicalKey,
            string overrideKey)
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

        private void DrawVariableOutput(
            SerializedProperty entry)
        {
            SerializedProperty enabled =
                entry.FindPropertyRelative("writeToVariable");
            SerializedProperty output =
                entry.FindPropertyRelative("outputVariable");
            EditorGUILayout.PropertyField(
                enabled,
                new GUIContent(
                    "Write To Variable",
                    "Writes the active fallback, cache, or remote value to " +
                    "a standard Scriptable Variable."));

            using (new EditorGUI.DisabledScope(!enabled.boolValue))
            {
                EditorGUILayout.PropertyField(
                    output,
                    new GUIContent(
                        "Output Variable",
                        "Use the field's Create action when no compatible " +
                        "standard Variable asset exists yet."));
            }

            if (!enabled.boolValue && output.objectReferenceValue != null)
            {
                EditorGUILayout.LabelField(
                    "The assigned Variable is preserved but will not be " +
                    "written while output is disabled.",
                    EditorStyles.miniLabel);
            }
        }

        private void DrawProviderAndCache()
        {
            EditorGUILayout.Space(6f);
            _showProviderAndCache = EditorGUILayout.Foldout(
                _showProviderAndCache,
                "Provider & Cache — Advanced",
                true);
            if (!_showProviderAndCache)
            {
                return;
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawProvider(_serializedConfig.FindProperty("source"));
                SerializedProperty isCacheDisabled =
                    _serializedConfig.FindProperty("isCacheDisabled");
                bool isCacheEnabled = !isCacheDisabled.boolValue;
                bool nextCacheEnabled = EditorGUILayout.Toggle(
                    new GUIContent(
                        "Save Last Valid Values",
                        "Persist the last valid logical snapshot through " +
                        "the Save module."),
                    isCacheEnabled);
                if (nextCacheEnabled != isCacheEnabled)
                {
                    isCacheDisabled.boolValue = !nextCacheEnabled;
                    isCacheEnabled = nextCacheEnabled;
                }

                if (isCacheEnabled)
                {
                    EditorGUILayout.PropertyField(
                        _serializedConfig.FindProperty("cacheKey"),
                        new GUIContent(
                            "Cache Key",
                            "Save key for the last valid logical snapshot."));
                }
                else
                {
                    EditorGUILayout.LabelField(
                        "Remote Config runs without Save when caching is " +
                        "disabled.",
                        EditorStyles.miniLabel);
                }
            }
        }

        private void DrawProvider(SerializedProperty source)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PropertyField(
                    source,
                    new GUIContent("Provider (Optional)"));

                if (source.objectReferenceValue != null)
                {
                    if (GUILayout.Button("Ping", GUILayout.Width(58f)))
                    {
                        Selection.activeObject = source.objectReferenceValue;
                        EditorGUIUtility.PingObject(
                            source.objectReferenceValue);
                    }
                    return;
                }

                if (_providerTypes.Count == 0)
                {
                    if (GUILayout.Button(
                            "Package Setup",
                            GUILayout.Width(96f)))
                    {
                        EditorApplication.ExecuteMenuItem(
                            "Tools/Unity Architect/Package Setup");
                    }
                    return;
                }

                if (GUILayout.Button("Create", GUILayout.Width(58f)))
                {
                    ShowCreateProviderMenu();
                }
            }
        }

        private static void DrawTypedValue(
            SerializedProperty entry,
            int typeIndex)
        {
            RemoteConfigValueType type =
                (RemoteConfigValueType)typeIndex;
            switch (type)
            {
                case RemoteConfigValueType.String:
                    EditorGUILayout.PropertyField(
                        entry.FindPropertyRelative("stringValue"),
                        new GUIContent("Default Value"));
                    break;
                case RemoteConfigValueType.Boolean:
                    EditorGUILayout.PropertyField(
                        entry.FindPropertyRelative("booleanValue"),
                        new GUIContent("Default Value"));
                    break;
                case RemoteConfigValueType.Integer:
                    EditorGUILayout.PropertyField(
                        entry.FindPropertyRelative("integerValue"),
                        new GUIContent(
                            "Default Value",
                            "Stored as an integer locally and mapped to " +
                            "Firebase Number."));
                    break;
                case RemoteConfigValueType.Number:
                    EditorGUILayout.PropertyField(
                        entry.FindPropertyRelative("numberValue"),
                        new GUIContent("Default Value"));
                    break;
                case RemoteConfigValueType.Json:
                    DrawJsonValue(
                        entry.FindPropertyRelative("jsonValue"));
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
            json.stringValue = EditorGUILayout.TextArea(
                json.stringValue,
                GUILayout.Height(82f));
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Validate JSON"))
                {
                    ShowJsonValidation(json.stringValue);
                }

                if (GUILayout.Button("Format JSON"))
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
                EditorUtility.DisplayDialog(
                    "Remote Config JSON",
                    "The JSON value is valid.",
                    "OK");
            }
            catch (Exception exception)
            {
                ShowInvalidJson(exception);
            }
        }

        private static void ShowInvalidJson(Exception exception)
        {
            EditorUtility.DisplayDialog(
                "Invalid Remote Config JSON",
                exception.Message,
                "OK");
        }

        private void BeginEntryCreation()
        {
            _entryDraft = new RemoteValueDraft();
            GUI.FocusControl(null);
        }

        private void CancelEntryCreation()
        {
            _entryDraft = null;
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

        private void ShowCreateProviderMenu()
        {
            var menu = new GenericMenu();
            for (int index = 0; index < _providerTypes.Count; index++)
            {
                Type providerType = _providerTypes[index];
                string label = _providerLabels[index];
                menu.AddItem(
                    new GUIContent(label),
                    false,
                    () => CreateProvider(providerType));
            }
            menu.ShowAsContext();
        }

        private void CreateProvider(Type providerType)
        {
            if (providerType == null ||
                providerType.IsAbstract ||
                !typeof(RemoteConfigSourceAsset).IsAssignableFrom(
                    providerType))
            {
                throw new InvalidOperationException(
                    "Remote Config provider type is invalid.");
            }

            string configPath = AssetDatabase.GetAssetPath(_selected);
            string directory = string.IsNullOrEmpty(configPath)
                ? "Assets"
                : Path.GetDirectoryName(configPath)?.Replace('\\', '/');
            string defaultName = providerType.Name.Replace(
                "Asset",
                string.Empty);
            string path = EditorUtility.SaveFilePanelInProject(
                $"Create {_providerLabels[_providerTypes.IndexOf(providerType)]}",
                defaultName,
                "asset",
                "Select where to save the Remote Config provider asset.",
                directory);
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            var provider = CreateInstance(providerType) as
                RemoteConfigSourceAsset;
            if (provider == null)
            {
                throw new InvalidOperationException(
                    $"Type '{providerType.FullName}' could not create a " +
                    "Remote Config provider asset.");
            }

            provider.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(provider, path);
            Undo.RegisterCreatedObjectUndo(
                provider,
                "Create Remote Config Provider");
            Undo.RecordObject(
                _selected,
                "Assign Remote Config Provider");
            _serializedConfig.Update();
            _serializedConfig.FindProperty("source")
                .objectReferenceValue = provider;
            _serializedConfig.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            CaptureSelectedDirtyCount();
            ValidateSelected();
            Selection.activeObject = provider;
            EditorGUIUtility.PingObject(provider);
        }

        private void CreateConfig()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Remote Config Asset",
                "RemoteConfig",
                "asset",
                "Select where to save the Remote Config asset.",
                "Assets");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            var config = CreateInstance<RemoteConfigConfig>();
            config.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(config, path);
            Undo.RegisterCreatedObjectUndo(config, "Create Remote Config");
            AssetDatabase.SaveAssets();
            RemoteConfigKeyCache.Invalidate();
            RefreshConfigs();
            Select(config);
            EditorGUIUtility.PingObject(config);
        }

        private void RefreshConfigs()
        {
            RemoteConfigConfig previous = _selected;
            RefreshProviderTypes();
            _configs.Clear();

            string[] guids = AssetDatabase.FindAssets(
                "t:RemoteConfigConfig");
            Array.Sort(guids, StringComparer.Ordinal);
            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index]);
                RemoteConfigConfig config =
                    AssetDatabase.LoadAssetAtPath<RemoteConfigConfig>(path);
                if (config != null)
                {
                    _configs.Add(config);
                }
            }

            if (previous != null && _configs.Contains(previous))
            {
                Select(previous);
            }
            else if (_selected == null && _configs.Count == 1)
            {
                Select(_configs[0]);
            }
            else if (_selected != null && !_configs.Contains(_selected))
            {
                Select(null);
            }

            Repaint();
        }

        private void RefreshProviderTypes()
        {
            _providerTypes.Clear();
            foreach (Type type in TypeCache.GetTypesDerivedFrom<
                         RemoteConfigSourceAsset>())
            {
                if (!type.IsAbstract &&
                    !type.IsGenericTypeDefinition &&
                    typeof(ScriptableObject).IsAssignableFrom(type))
                {
                    _providerTypes.Add(type);
                }
            }

            _providerTypes.Sort(
                (left, right) => string.Compare(
                    GetProviderDisplayName(left),
                    GetProviderDisplayName(right),
                    StringComparison.OrdinalIgnoreCase));
            _providerLabels = new string[_providerTypes.Count];
            for (int index = 0; index < _providerTypes.Count; index++)
            {
                _providerLabels[index] =
                    GetProviderDisplayName(_providerTypes[index]);
            }
        }

        private static string GetProviderDisplayName(Type type)
        {
            string name = type.Name.Replace(
                "SourceAsset",
                string.Empty);
            return ObjectNames.NicifyVariableName(name);
        }

        private void Select(RemoteConfigConfig config)
        {
            bool selectionChanged = config != _selected;
            _selected = config;
            _serializedConfig = config == null
                ? null
                : new SerializedObject(config);
            CaptureSelectedDirtyCount();
            if (selectionChanged)
            {
                _entryDraft = null;
                _selectedEntryIndex =
                    config != null && config.Entries.Count > 0
                        ? 0
                        : -1;
            }
            else
            {
                _selectedEntryIndex = config == null
                    ? -1
                    : Mathf.Min(
                        _selectedEntryIndex,
                        config.Entries.Count - 1);
            }
            ConfigureEntryList();
            ValidateSelected();
            Repaint();
        }

        private void ConfigureEntryList()
        {
            if (_serializedConfig == null)
            {
                _entryList = null;
                return;
            }

            SerializedProperty entries =
                _serializedConfig.FindProperty("entries");
            _entryList = new ReorderableList(
                _serializedConfig,
                entries,
                true,
                false,
                false,
                false)
            {
                elementHeight = 44f,
                index = _selectedEntryIndex,
                drawElementCallback = DrawReorderableEntryRow
            };
            _entryList.onSelectCallback = list =>
            {
                _selectedEntryIndex = list.index;
                GUI.FocusControl(null);
            };
            _entryList.onReorderCallback = list =>
            {
                _selectedEntryIndex = list.index;
                ValidateSelected();
            };
        }

        private void ValidateSelected()
        {
            if (_selected == null)
            {
                _validationMessage = string.Empty;
                _validationType = MessageType.None;
                return;
            }

            try
            {
                _selected.Validate();
                _validationMessage =
                    $"Valid: {_selected.Entries.Count} remote value(s).";
                _validationType = MessageType.Info;
            }
            catch (Exception exception)
            {
                _validationMessage = exception.Message;
                _validationType = MessageType.Error;
            }
        }

        private void DrawValidation()
        {
            if (!string.IsNullOrEmpty(_validationMessage))
            {
                EditorGUILayout.HelpBox(
                    _validationMessage,
                    _validationType);
            }
        }

        private void CaptureSelectedDirtyCount()
        {
            _selectedDirtyCount = _selected == null
                ? 0
                : EditorUtility.GetDirtyCount(_selected);
        }

        private bool MatchesFilter(string key, string description)
        {
            if (string.IsNullOrWhiteSpace(_filter))
            {
                return true;
            }

            return Contains(key, _filter) ||
                   Contains(description, _filter);
        }

        private static bool Contains(string value, string filter)
        {
            return value?.IndexOf(
                filter,
                StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsEditorBusy()
        {
            return EditorApplication.isPlayingOrWillChangePlaymode ||
                   EditorApplication.isCompiling ||
                   EditorApplication.isUpdating;
        }

        private void ScheduleRefresh()
        {
            if (_refreshScheduled)
            {
                return;
            }

            _refreshScheduled = true;
            EditorApplication.delayCall += RefreshAfterProjectChange;
        }

        private void RefreshAfterProjectChange()
        {
            EditorApplication.delayCall -= RefreshAfterProjectChange;
            _refreshScheduled = false;
            if (this != null)
            {
                RefreshConfigs();
            }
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
