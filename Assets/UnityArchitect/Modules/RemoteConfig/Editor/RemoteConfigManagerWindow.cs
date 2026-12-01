using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Systems.RemoteConfig;

namespace UnityArchitect.Platforms.Unity.RemoteConfig.Editor
{
    public sealed class RemoteConfigManagerWindow : EditorWindow
    {
        private const string MenuPath =
            "Tools/Unity Architect/Remote Config/Remote Config Manager";
        private const float WideValuesThreshold = 660f;
        private static readonly GUILayoutOption[] AssetLabelOptions =
        {
            GUILayout.Width(38f)
        };
        private static readonly GUILayoutOption[] SetupLabelOptions =
        {
            GUILayout.Width(44f)
        };
        private static readonly GUILayoutOption[] ProviderSummaryOptions =
        {
            GUILayout.MaxWidth(210f)
        };
        private static readonly GUILayoutOption[] FixedValueListOptions =
        {
            GUILayout.Width(270f),
            GUILayout.MinHeight(290f),
            GUILayout.ExpandHeight(true)
        };
        private static readonly GUILayoutOption[] FlexibleValueListOptions =
        {
            GUILayout.MinHeight(220f),
            GUILayout.ExpandWidth(true)
        };
        private static readonly GUILayoutOption[] ClearButtonOptions =
        {
            GUILayout.Width(46f)
        };
        private static readonly GUILayoutOption[] SelectedDetailOptions =
        {
            GUILayout.ExpandWidth(true),
            GUILayout.MinHeight(290f),
            GUILayout.ExpandHeight(true)
        };
        private static readonly GUILayoutOption[] RemoveButtonOptions =
        {
            GUILayout.Width(70f)
        };
        private static readonly GUILayoutOption[] DescriptionOptions =
        {
            GUILayout.Height(54f)
        };
        private static readonly GUILayoutOption[] JsonOptions =
        {
            GUILayout.Height(82f)
        };
        private static readonly GUIContent LogicalKeyContent =
            new GUIContent(
                "Logical Key",
                "Stable key used by Game code, pickers, snapshots, and cache.");
        private static readonly GUIContent DraftLogicalKeyContent =
            new GUIContent(
                "Logical Key",
                "Stable key used by Game code, snapshots, and cache.");
        private static readonly GUIContent ValueTypeContent =
            new GUIContent("Value Type");
        private static readonly GUIContent AndroidProviderKeyContent =
            new GUIContent("Android Provider Key");
        private static readonly GUIContent IosProviderKeyContent =
            new GUIContent("iOS Provider Key");
        private static readonly GUIContent WriteToVariableContent =
            new GUIContent(
                "Write To Variable",
                "Writes the active fallback, cache, or remote value to a " +
                "standard Scriptable Variable.");
        private static readonly GUIContent OutputVariableContent =
            new GUIContent(
                "Output Variable",
                "Use the field's Create action when no compatible standard " +
                "Variable asset exists yet.");
        private static readonly GUIContent SaveLastValuesContent =
            new GUIContent(
                "Save Last Valid Values",
                "Persist the last valid logical snapshot through the Save " +
                "module.");
        private static readonly GUIContent CacheKeyContent =
            new GUIContent(
                "Cache Key",
                "Save key for the last valid logical snapshot.");
        private static readonly GUIContent ProviderContent =
            new GUIContent("Provider (Optional)");
        private static readonly GUIContent DefaultValueContent =
            new GUIContent("Default Value");
        private static readonly GUIContent IntegerDefaultValueContent =
            new GUIContent(
                "Default Value",
                "Stored as an integer locally and mapped to Firebase Number.");

        private readonly List<RemoteConfigConfig> _configs =
            new List<RemoteConfigConfig>();
        private readonly List<Type> _providerTypes = new List<Type>();
        private readonly List<EntryListSnapshot> _entrySnapshots =
            new List<EntryListSnapshot>();
        private readonly EditorUiList.SearchFilter<EntryListSnapshot>
            _entrySearchFilter =
                new EditorUiList.SearchFilter<EntryListSnapshot>(
                    MatchesEntrySearch);
        private readonly GUIContent _setupSummaryContent = new GUIContent();
        private readonly GUIContent _providerSummaryContent = new GUIContent();
        private readonly GUIContent _remoteValuesTitleContent =
            new GUIContent("Remote Values (0)");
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
        private int _entrySnapshotVersion;
        private int _draftVersion;
        private int _validatedDraftVersion = -1;
        private int _validatedDraftEntriesVersion = -1;
        private bool _draftIsValid;
        private string _draftValidationReason = string.Empty;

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
            _serializedConfig?.Dispose();
            _serializedConfig = null;
            _selected = null;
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
            RebuildEntrySnapshots();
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
                DrawSetupSummary();
                DrawRemoteValues(entries);
                DrawProviderAndCache();
            }
            EditorGUILayout.EndScrollView();

            if (_serializedConfig.ApplyModifiedProperties())
            {
                EditorUtility.SetDirty(_selected);
                CaptureSelectedDirtyCount();
                RebuildEntrySnapshots();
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
            EditorGUILayout.Space(EditorUiMetrics.OuterPadding);
            EditorUiLayout.DrawPageHeader(
                "Remote Config Manager",
                "Values resolve in this order: typed local fallback, an " +
                "optional valid last-known cache, then a valid provider " +
                "payload. Game code " +
                "and cache always use the logical key; Android and iOS " +
                "overrides affect only the provider boundary.");
        }

        private void DrawConfigurationSelection()
        {
            if (EditorGUIUtility.currentViewWidth < 420f)
            {
                using (new EditorGUILayout.HorizontalScope(
                           EditorStyles.toolbar))
                {
                    GUILayout.Label("Asset");
                    GUILayout.FlexibleSpace();
                    DrawCreateAssetButton();
                    DrawRefreshButton();
                }

                using (new EditorGUILayout.HorizontalScope(
                           EditorStyles.toolbar))
                {
                    DrawConfigurationSelector();
                    DrawPingButton();
                }
                return;
            }

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("Asset", AssetLabelOptions);
                DrawConfigurationSelector();
                DrawCreateAssetButton();
                DrawPingButton();
                DrawRefreshButton();
            }
        }

        private void DrawConfigurationSelector()
        {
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
        }

        private void DrawCreateAssetButton()
        {
            using (new EditorGUI.DisabledScope(IsEditorBusy()))
            {
                if (EditorUiLayout.ToolbarButton(
                        "Create",
                        EditorUiMetrics.CompactActionWidth,
                        "Create a Remote Config asset."))
                {
                    CreateConfig();
                }
            }
        }

        private void DrawPingButton()
        {
            using (new EditorGUI.DisabledScope(_selected == null))
            {
                if (EditorUiLayout.ToolbarButton(
                        "Ping",
                        EditorUiMetrics.CompactActionWidth,
                        "Reveal the selected Remote Config asset."))
                {
                    Selection.activeObject = _selected;
                    EditorGUIUtility.PingObject(_selected);
                }
            }
        }

        private void DrawRefreshButton()
        {
            if (EditorUiLayout.ToolbarButton(
                    "Refresh",
                    EditorUiMetrics.CompactActionWidth,
                    "Refresh Remote Config assets."))
            {
                RefreshConfigs();
            }
        }

        private void DrawSetupSummary()
        {
            if (EditorGUIUtility.currentViewWidth < 420f)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(
                        _setupSummaryContent,
                        EditorStyles.miniLabel);
                    EditorGUILayout.LabelField(
                        _providerSummaryContent,
                        EditorStyles.miniLabel);
                }
                return;
            }

            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    "Setup",
                    EditorStyles.boldLabel,
                    SetupLabelOptions);
                EditorGUILayout.LabelField(
                    _setupSummaryContent,
                    EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                EditorGUILayout.LabelField(
                    _providerSummaryContent,
                    EditorStyles.miniLabel,
                    ProviderSummaryOptions);
            }
        }

        private void DrawRemoteValues(SerializedProperty entries)
        {
            EditorGUILayout.Space(6f);
            if (EditorGUIUtility.currentViewWidth < WideValuesThreshold)
            {
                DrawRemoteValueList(entries, false);
                GUILayout.Space(6f);
                DrawSelectedEntry(entries);
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawRemoteValueList(entries, true);
                GUILayout.Space(6f);
                DrawSelectedEntry(entries);
            }
        }

        private void DrawRemoteValueList(
            SerializedProperty entries,
            bool fixedWidth)
        {
            using (new EditorGUILayout.VerticalScope(
                       EditorStyles.helpBox,
                       fixedWidth
                           ? FixedValueListOptions
                           : FlexibleValueListOptions))
            {
                EditorUiLayout.DrawSectionHeader(
                    _remoteValuesTitleContent.text);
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
                                ClearButtonOptions))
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
                    IReadOnlyList<int> visibleIndices =
                        _entrySearchFilter.GetVisibleIndices(
                            _entrySnapshots,
                            _filter,
                            _entrySnapshotVersion);
                    for (int visibleIndex = 0;
                         visibleIndex < visibleIndices.Count;
                         visibleIndex++)
                    {
                        anyVisible = true;
                        DrawEntryRow(visibleIndices[visibleIndex]);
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
                    if (EditorUiLayout.PrimaryButton(
                            "Add Value"))
                    {
                        BeginEntryCreation();
                    }
                }
            }
        }

        private static void DrawDraftRow()
        {
            EditorUiList.SelectableRow(
                EditorGUIUtility.TrTextContent("New Remote Value"),
                EditorGUIUtility.TrTextContent("Draft · Not saved"),
                null,
                true,
                false);
        }

        private void DrawEntryRow(
            int index)
        {
            if (index < 0 || index >= _entrySnapshots.Count)
            {
                return;
            }

            EntryListSnapshot snapshot = _entrySnapshots[index];
            bool selected = index == _selectedEntryIndex;
            if (EditorUiList.SelectableRow(
                    snapshot.Primary,
                    snapshot.Secondary,
                    null,
                    selected,
                    _entryDraft == null))
            {
                _selectedEntryIndex = index;
                if (_entryList != null)
                {
                    _entryList.index = index;
                }
                GUI.FocusControl(null);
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

            if (index >= _entrySnapshots.Count)
            {
                return;
            }

            EntryListSnapshot snapshot = _entrySnapshots[index];
            EditorUiList.RowLayout layout =
                EditorUiList.CalculateRowLayout(
                    row,
                    EditorGUIUtility.singleLineHeight,
                    true);
            EditorGUI.LabelField(
                layout.Primary,
                snapshot.Primary,
                EditorUiStyles.ListPrimary);
            EditorGUI.LabelField(
                layout.Secondary,
                snapshot.Secondary,
                EditorUiStyles.ListSecondary);
        }

        private void DrawSelectedEntry(SerializedProperty entries)
        {
            using (new EditorGUILayout.VerticalScope(
                       EditorStyles.helpBox,
                       SelectedDetailOptions))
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
                            RemoveButtonOptions))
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
                    LogicalKeyContent);
                SerializedProperty type =
                    entry.FindPropertyRelative("type");
                EditorGUILayout.PropertyField(
                    type,
                    ValueTypeContent);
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
                    DescriptionOptions);
            }
        }

        private void DrawEntryDraft(SerializedProperty entries)
        {
            EditorUiLayout.DrawSectionHeader("Create Remote Value");

            EditorGUI.BeginChangeCheck();
            DrawDetailHeading("Required Definition");
            _entryDraft.Key = EditorGUILayout.TextField(
                DraftLogicalKeyContent,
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
                DescriptionOptions);
            if (EditorGUI.EndChangeCheck())
            {
                _draftVersion++;
                _validatedDraftVersion = -1;
            }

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
                if (EditorUiLayout.CompactButton(
                        "Cancel",
                        96f))
                {
                    CancelEntryCreation();
                    return;
                }

                using (new EditorGUI.DisabledScope(!isValid))
                {
                    if (EditorUiLayout.CompactButton(
                            "Create",
                            96f,
                            "Create this Remote Config value."))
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
                        IntegerDefaultValueContent,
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
                        JsonOptions);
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

        private bool ValidateDraft(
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
                AndroidProviderKeyContent);
            EditorGUILayout.PropertyField(
                entry.FindPropertyRelative("iosKeyOverride"),
                IosProviderKeyContent);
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
                WriteToVariableContent);

            using (new EditorGUI.DisabledScope(!enabled.boolValue))
            {
                EditorGUILayout.PropertyField(
                    output,
                    OutputVariableContent);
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
                    SaveLastValuesContent,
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
                        CacheKeyContent);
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
            if (EditorGUIUtility.currentViewWidth < 420f)
            {
                using (new EditorGUILayout.VerticalScope())
                {
                    EditorGUILayout.PropertyField(
                        source,
                        ProviderContent);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();
                        DrawProviderAction(source);
                    }
                }
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PropertyField(source, ProviderContent);
                DrawProviderAction(source);
            }
        }

        private void DrawProviderAction(SerializedProperty source)
        {
            if (source.objectReferenceValue != null)
            {
                if (EditorUiLayout.CompactButton("Ping", 58f))
                {
                    Selection.activeObject = source.objectReferenceValue;
                    EditorGUIUtility.PingObject(
                        source.objectReferenceValue);
                }
                return;
            }

            if (_providerTypes.Count == 0)
            {
                if (EditorUiLayout.CompactButton(
                        "Package Setup",
                        96f))
                {
                    EditorApplication.ExecuteMenuItem(
                        "Tools/Unity Architect/Package Setup");
                }
                return;
            }

            if (EditorUiLayout.CompactButton("Create", 58f))
            {
                ShowCreateProviderMenu();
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
                        DefaultValueContent);
                    break;
                case RemoteConfigValueType.Boolean:
                    EditorGUILayout.PropertyField(
                        entry.FindPropertyRelative("booleanValue"),
                        DefaultValueContent);
                    break;
                case RemoteConfigValueType.Integer:
                    EditorGUILayout.PropertyField(
                        entry.FindPropertyRelative("integerValue"),
                        IntegerDefaultValueContent);
                    break;
                case RemoteConfigValueType.Number:
                    EditorGUILayout.PropertyField(
                        entry.FindPropertyRelative("numberValue"),
                        DefaultValueContent);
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
                JsonOptions);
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
            if (_serializedConfig != null &&
                _serializedConfig.targetObject != config)
            {
                _serializedConfig.Dispose();
                _serializedConfig = null;
            }
            _selected = config;
            if (_serializedConfig == null && config != null)
            {
                _serializedConfig = new SerializedObject(config);
            }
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
            RebuildEntrySnapshots();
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
                elementHeight = EditorUiList.GetRowHeight(true),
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
                RebuildEntrySnapshots();
                ValidateSelected();
            };
        }

        private void RebuildEntrySnapshots()
        {
            _entrySnapshots.Clear();
            int platformOverrideCount = 0;
            int outputCount = 0;
            if (_serializedConfig != null)
            {
                SerializedProperty entries =
                    _serializedConfig.FindProperty("entries");
                for (int index = 0; index < entries.arraySize; index++)
                {
                    SerializedProperty entry =
                        entries.GetArrayElementAtIndex(index);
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
                    if (hasPlatformOverride)
                    {
                        platformOverrideCount++;
                    }
                    if (writesToVariable)
                    {
                        outputCount++;
                    }
                    string display = string.IsNullOrWhiteSpace(key)
                        ? $"Untitled Value {index + 1}"
                        : key.Trim();
                    string summary = writesToVariable
                        ? $"{type} · Variable output"
                        : $"{type} · Direct access";
                    if (hasPlatformOverride)
                    {
                        summary += " · Platform keys";
                    }

                    string description = entry
                        .FindPropertyRelative("description").stringValue ??
                        string.Empty;
                    _entrySnapshots.Add(
                        new EntryListSnapshot(
                            display,
                            summary,
                            description));
                }

                SerializedProperty source =
                    _serializedConfig.FindProperty("source");
                string providerName = source.objectReferenceValue == null
                    ? _serializedConfig.FindProperty("isCacheDisabled").boolValue
                        ? "Local fallback"
                        : "Local fallback + cache"
                    : source.objectReferenceValue.name;
                _providerSummaryContent.text = providerName;
                _providerSummaryContent.tooltip = providerName;
            }
            else
            {
                _providerSummaryContent.text = "No asset selected";
                _providerSummaryContent.tooltip = string.Empty;
            }

            _setupSummaryContent.text =
                $"{_entrySnapshots.Count} values · {outputCount} outputs · " +
                $"{platformOverrideCount} platform keys";
            _setupSummaryContent.tooltip = _setupSummaryContent.text;
            _remoteValuesTitleContent.text =
                $"Remote Values ({_entrySnapshots.Count})";

            _entrySnapshotVersion++;
            _entrySearchFilter.Invalidate();
            _validatedDraftEntriesVersion = -1;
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
            if (string.IsNullOrEmpty(_validationMessage))
            {
                return;
            }

            if (_validationType == MessageType.Error)
            {
                EditorGUILayout.HelpBox(_validationMessage, MessageType.Error);
                return;
            }

            EditorUiLayout.DrawStatus(_validationMessage);
        }

        private void CaptureSelectedDirtyCount()
        {
            _selectedDirtyCount = _selected == null
                ? 0
                : EditorUtility.GetDirtyCount(_selected);
        }

        private static bool MatchesEntrySearch(
            EntryListSnapshot entry,
            string filter)
        {
            return Contains(entry.Primary.text, filter) ||
                   Contains(entry.Secondary.text, filter) ||
                   Contains(entry.Description, filter);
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

        private sealed class EntryListSnapshot
        {
            public EntryListSnapshot(
                string key,
                string summary,
                string description)
            {
                Primary = new GUIContent(key, key);
                Secondary = new GUIContent(summary, summary);
                Description = description ?? string.Empty;
            }

            public GUIContent Primary { get; }
            public GUIContent Secondary { get; }
            public string Description { get; }
        }
    }
}
