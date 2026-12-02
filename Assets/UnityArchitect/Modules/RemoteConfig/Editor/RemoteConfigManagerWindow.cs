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
    public sealed partial class RemoteConfigManagerWindow : EditorWindow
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
            new GUIContent("Logical Key", "Stable key used by Game code, pickers, snapshots, and cache.");
        private static readonly GUIContent DraftLogicalKeyContent =
            new GUIContent("Logical Key", "Stable key used by Game code, snapshots, and cache.");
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
            new GUIContent("Cache Key", "Save key for the last valid logical snapshot.");
        private static readonly GUIContent ProviderContent =
            new GUIContent("Provider (Optional)");
        private static readonly GUIContent DefaultValueContent =
            new GUIContent("Default Value");
        private static readonly GUIContent IntegerDefaultValueContent =
            new GUIContent("Default Value", "Stored as an integer locally and mapped to Firebase Number.");

        private readonly List<RemoteConfigConfig> _configs =
            new List<RemoteConfigConfig>();
        private readonly List<Type> _providerTypes = new List<Type>();
        private readonly List<EntryListSnapshot> _entrySnapshots =
            new List<EntryListSnapshot>();
        private readonly EditorUiList.SearchFilter<EntryListSnapshot>
            _entrySearchFilter =
                new EditorUiList.SearchFilter<EntryListSnapshot>(MatchesEntrySearch);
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

        internal static void Open(RemoteConfigConfig config, int entryIndex)
        {
            Open(config, entryIndex, false);
        }

        internal static void OpenForCreation(RemoteConfigConfig config)
        {
            Open(config, null, true);
        }

        private static void Open(RemoteConfigConfig config, int? entryIndex, bool beginCreation)
        {
            RemoteConfigManagerWindow window =
                GetWindow<RemoteConfigManagerWindow>();
            window.titleContent = new GUIContent("Remote Config Manager");
            window.minSize = new Vector2(700f, 520f);
            window.RefreshConfigs();
            window.Select(config);
            if (entryIndex.HasValue && config != null)
            {
                window._selectedEntryIndex = Mathf.Clamp(entryIndex.Value, 0, Mathf.Max(0, config.Entries.Count - 1));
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
                using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
                {
                    GUILayout.Label("Asset");
                    GUILayout.FlexibleSpace();
                    DrawCreateAssetButton();
                    DrawRefreshButton();
                }

                using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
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
                (RemoteConfigConfig)EditorGUILayout.ObjectField(_selected, typeof(RemoteConfigConfig), false);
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
                    EditorGUILayout.LabelField(_setupSummaryContent, EditorStyles.miniLabel);
                    EditorGUILayout.LabelField(_providerSummaryContent, EditorStyles.miniLabel);
                }
                return;
            }

            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Setup", EditorStyles.boldLabel, SetupLabelOptions);
                EditorGUILayout.LabelField(_setupSummaryContent, EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                EditorGUILayout.LabelField(_providerSummaryContent, EditorStyles.miniLabel, ProviderSummaryOptions);
            }
        }

        private void RefreshConfigs()
        {
            RemoteConfigConfig previous = _selected;
            RefreshProviderTypes();
            _configs.Clear();

            string[] guids = AssetDatabase.FindAssets("t:RemoteConfigConfig");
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
                    : Mathf.Min(_selectedEntryIndex, config.Entries.Count - 1);
            }
            RebuildEntrySnapshots();
            ConfigureEntryList();
            ValidateSelected();
            Repaint();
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

        private static bool IsEditorBusy()
        {
            return EditorUiProperty.IsAuthoringBusy();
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
    }
}
