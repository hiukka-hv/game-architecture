using System;
using System.Collections.Generic;
using System.IO;
using Unity.Notifications;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.LocalNotifications.Editor
{
    public sealed partial class LocalNotificationsManagerWindow : EditorWindow
    {
        private enum ManagerTab
        {
            Setup,
            Notifications
        }

        private const string MenuPath =
            "Tools/Unity Architect/Local Notifications/Local Notifications Manager";
        private const string UnitySettingsPath =
            "Project/Mobile Notifications";
        private const double ProjectChangeDebounceSeconds = 0.25d;
        private static readonly string[] ManagerTabs =
        {
            "Setup",
            "Notifications"
        };
        private static readonly GUILayoutOption[] ManagerToolbarOptions =
        {
            GUILayout.Height(EditorUiMetrics.ToolbarHeight)
        };
        private static readonly GUILayoutOption[] ConfigurationLabelOptions =
        {
            GUILayout.Width(88f)
        };
        private static readonly GUILayoutOption[] TemplateLabelOptions =
        {
            GUILayout.Width(104f)
        };
        private static readonly GUIContent RescheduleContent = new GUIContent(
            "Reschedule After Restart",
            "Preserve pending Android notifications after device reboot.");
        private static readonly GUIContent ExactSchedulingContent =
            new GUIContent(
                "Exact Scheduling",
                "Inexact scheduling is recommended unless exact timing " +
                "is a core product requirement.");

        private LocalNotificationsConfig[] _configurations =
            Array.Empty<LocalNotificationsConfig>();
        private LocalNotificationTemplate[] _templates =
            Array.Empty<LocalNotificationTemplate>();
        private LocalNotificationsConfig _configuration;
        private SerializedObject _serializedConfiguration;
        private LocalNotificationTemplate _selectedTemplate;
        private readonly LocalNotificationListGUI _notificationListGUI =
            new LocalNotificationListGUI();
        private readonly Dictionary<int, string> _templateValidationById =
            new Dictionary<int, string>();
        private string[] _groupKeys = Array.Empty<string>();
        private readonly List<string> _validationMessages =
            new List<string>();
        private readonly List<string> _templateValidationMessages =
            new List<string>();
        private readonly GUIContent _templateCountContent =
            new GUIContent("Templates (0)");
        private ManagerTab _selectedTab;
        private Vector2 _scroll;
        private string _templateSearch = string.Empty;
        private bool _showAdvancedUnitySettings;
        private bool _iosAutomaticAuthorization;
        private bool _androidRescheduleOnRestart;
        private AndroidExactSchedulingOption _androidExactScheduling;
        private bool _androidUseCustomActivity;
        private string _androidCustomActivity = string.Empty;
        private bool _unitySettingsDirty;
        private double _refreshDueTime;
        private GUIStyle _toolbarSearchStyle;

        [MenuItem(MenuPath)]
        public static void Open()
        {
            LocalNotificationsManagerWindow window =
                GetWindow<LocalNotificationsManagerWindow>("Local Notifications Manager");
            window.minSize = new Vector2(620f, 480f);
        }

        public static void Open(LocalNotificationsConfig configuration)
        {
            LocalNotificationsManagerWindow window =
                GetWindow<LocalNotificationsManagerWindow>("Local Notifications Manager");
            window.minSize = new Vector2(620f, 480f);
            window.SelectConfiguration(configuration);
        }

        public static void Open(LocalNotificationTemplate template)
        {
            LocalNotificationsManagerWindow window =
                GetWindow<LocalNotificationsManagerWindow>("Local Notifications Manager");
            window.minSize = new Vector2(620f, 480f);
            window.RefreshNow();
            window._selectedTab = ManagerTab.Notifications;
            window.SelectTemplate(template);
            window._notificationListGUI.Select(template, true);
        }

        private void OnEnable()
        {
            EditorApplication.projectChanged += OnProjectChanged;
            Undo.undoRedoPerformed += ScheduleRefresh;
            Undo.postprocessModifications += OnPostprocessModifications;
            RefreshNow();
        }

        private void OnDisable()
        {
            EditorApplication.projectChanged -= OnProjectChanged;
            Undo.undoRedoPerformed -= ScheduleRefresh;
            Undo.postprocessModifications -= OnPostprocessModifications;
            EditorApplication.update -= RefreshWhenDue;
            _serializedConfiguration?.Dispose();
            _serializedConfiguration = null;
            _notificationListGUI.Dispose();
        }

        private void OnGUI()
        {
            DrawHeader();
            _selectedTab = (ManagerTab)GUILayout.Toolbar((int)_selectedTab, ManagerTabs, ManagerToolbarOptions);
            EditorGUILayout.Space(4f);

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            if (_selectedTab == ManagerTab.Setup)
            {
                DrawConfigurationToolbar();
                DrawSetupSummary();

                if (_configuration == null ||
                    _serializedConfiguration == null)
                {
                    EditorGUILayout.HelpBox(
                        "Create or assign a Local Notifications Config before " +
                        "editing Android channel and presentation settings.",
                        MessageType.Info);
                }
                else
                {
                    DrawConfiguration();
                }

                DrawUnityPackageSettings();
                DrawValidation();
            }
            else
            {
                DrawNotifications();
            }
            EditorGUILayout.EndScrollView();
        }

        private static void DrawHeader()
        {
            EditorGUILayout.Space(EditorUiMetrics.OuterPadding);
            EditorUiLayout.DrawPageHeader(
                "Local Notifications Manager",
                "Configure offline Android/iOS notifications here. " +
                "Permission remains explicit and Game-owned; initialization " +
                "never opens the system permission prompt or schedules content. " +
                "Use Notifications to author reusable data assets.");
        }

        private void DrawConfigurationToolbar()
        {
            if (EditorGUIUtility.currentViewWidth < 420f)
            {
                using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
                {
                    GUILayout.Label("Configuration");
                    GUILayout.FlexibleSpace();
                    DrawCreateConfigurationButton();
                    DrawRefreshButton();
                }

                using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
                {
                    DrawConfigurationSelector();
                    DrawPingConfigurationButton();
                }
                return;
            }

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("Configuration", ConfigurationLabelOptions);
                DrawConfigurationSelector();
                DrawCreateConfigurationButton();
                DrawPingConfigurationButton();
                DrawRefreshButton();
            }
        }

        private void DrawConfigurationSelector()
        {
            EditorGUI.BeginChangeCheck();
            LocalNotificationsConfig selected =
                (LocalNotificationsConfig)EditorGUILayout.ObjectField(
                    _configuration,
                    typeof(LocalNotificationsConfig),
                    false);
            if (EditorGUI.EndChangeCheck())
            {
                SelectConfiguration(selected);
            }
        }

        private void DrawCreateConfigurationButton()
        {
            using (new EditorGUI.DisabledScope(IsEditorBusy()))
            {
                if (EditorUiLayout.ToolbarButton(
                        "Create",
                        EditorUiMetrics.CompactActionWidth,
                        "Create a Local Notifications configuration."))
                {
                    CreateConfiguration();
                }
            }
        }

        private void DrawPingConfigurationButton()
        {
            using (new EditorGUI.DisabledScope(_configuration == null))
            {
                if (EditorUiLayout.ToolbarButton(
                        "Ping",
                        EditorUiMetrics.CompactActionWidth,
                        "Reveal the selected configuration."))
                {
                    Selection.activeObject = _configuration;
                    EditorGUIUtility.PingObject(_configuration);
                }
            }
        }

        private void DrawRefreshButton()
        {
            if (EditorUiLayout.ToolbarButton(
                    "Refresh",
                    EditorUiMetrics.CompactActionWidth,
                    "Refresh Local Notifications assets and settings."))
            {
                RefreshNow();
            }
        }

        private void DrawSetupSummary()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorUiLayout.DrawSectionHeader("Setup Summary");
                EditorGUILayout.LabelField("Configuration", _configuration == null ? "Missing" : _configuration.name);
                EditorGUILayout.LabelField(
                    "Permission Policy",
                    _iosAutomaticAuthorization
                        ? "Repair required"
                        : "Explicit (Recommended)");
                EditorGUILayout.LabelField(
                    "Android Restart Recovery",
                    _androidRescheduleOnRestart
                        ? "Enabled"
                        : "Disabled");
                EditorGUILayout.LabelField("Android Icons", "Unity Mobile Notifications Settings");
            }
        }

        private void DrawConfiguration()
        {
            _serializedConfiguration.Update();

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorUiLayout.DrawSectionHeader("Notification Configuration");

            using (new EditorGUI.DisabledScope(IsEditorBusy()))
            {
                EditorGUILayout.PropertyField(_serializedConfiguration.FindProperty("registryKey"));

                EditorGUILayout.Space(4f);
                EditorUiLayout.DrawSectionHeader("Android Channel");
                EditorGUILayout.PropertyField(_serializedConfiguration.FindProperty( "androidChannelId"));
                EditorGUILayout.PropertyField(_serializedConfiguration.FindProperty( "androidChannelName"));
                EditorGUILayout.PropertyField(_serializedConfiguration.FindProperty( "androidChannelDescription"));

                EditorGUILayout.Space(4f);
                EditorUiLayout.DrawSectionHeader("Presentation");
                EditorGUILayout.PropertyField(_serializedConfiguration.FindProperty("alert"));
                EditorGUILayout.PropertyField(_serializedConfiguration.FindProperty("badge"));
                EditorGUILayout.PropertyField(_serializedConfiguration.FindProperty("sound"));
                EditorGUILayout.PropertyField(_serializedConfiguration.FindProperty("vibrate"));
            }

            if (_serializedConfiguration.ApplyModifiedProperties())
            {
                EditorUtility.SetDirty(_configuration);
                RefreshValidation();
            }
        }

        private void DrawValidation()
        {
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorUiLayout.DrawSectionHeader("Validation");

            if (_validationMessages.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "Local Notifications setup is valid in the Editor. " +
                    "Permission, delivery, tap payload, reboot and timezone " +
                    "behavior still require Android/iOS device validation.",
                    MessageType.Info);
                return;
            }

            for (int index = 0;
                 index < _validationMessages.Count;
                 index++)
            {
                EditorGUILayout.HelpBox(_validationMessages[index], MessageType.Error);
            }
        }

        private void RefreshNow()
        {
            string[] guids = AssetDatabase.FindAssets("t:LocalNotificationsConfig");
            var configurations = new List<LocalNotificationsConfig>();

            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index]);
                LocalNotificationsConfig configuration =
                    AssetDatabase.LoadAssetAtPath<LocalNotificationsConfig>(path);

                if (configuration != null)
                {
                    configurations.Add(configuration);
                }
            }

            configurations.Sort(
                (left, right) => string.CompareOrdinal(
                    AssetDatabase.GetAssetPath(left),
                    AssetDatabase.GetAssetPath(right)));
            _configurations = configurations.ToArray();

            if (_configuration == null ||
                Array.IndexOf(_configurations, _configuration) < 0)
            {
                SelectConfiguration(_configurations.Length == 0 ? null : _configurations[0]);
            }
            else
            {
                _serializedConfiguration =
                    new SerializedObject(_configuration);
            }

            string[] templateGuids = AssetDatabase.FindAssets("t:LocalNotificationTemplate");
            var templates = new List<LocalNotificationTemplate>();

            for (int index = 0; index < templateGuids.Length; index++)
            {
                string path =
                    AssetDatabase.GUIDToAssetPath(templateGuids[index]);
                LocalNotificationTemplate template =
                    AssetDatabase.LoadAssetAtPath<LocalNotificationTemplate>(path);

                if (template != null)
                {
                    templates.Add(template);
                }
            }

            templates.Sort(
                (left, right) => string.CompareOrdinal(
                    AssetDatabase.GetAssetPath(left),
                    AssetDatabase.GetAssetPath(right)));
            _templates = templates.ToArray();
            _templateCountContent.text = $"Templates ({_templates.Length})";
            _notificationListGUI.SetTemplates(_templates);

            if (_selectedTemplate == null ||
                Array.IndexOf(_templates, _selectedTemplate) < 0)
            {
                SelectTemplate(_templates.Length == 0 ? null : _templates[0]);
            }
            else
            {
                _notificationListGUI.Select(_selectedTemplate);
            }

            ReadUnitySettings();
            RefreshValidation();
            RefreshTemplateValidation();
            Repaint();
        }

        private void SelectConfiguration(LocalNotificationsConfig configuration)
        {
            _configuration = configuration;
            _serializedConfiguration = configuration == null
                ? null
                : new SerializedObject(configuration);
            RefreshValidation();
            Repaint();
        }

        private void CreateConfiguration()
        {
            string directory = "Assets";

            if (_configuration != null)
            {
                string currentPath =
                    AssetDatabase.GetAssetPath(_configuration);
                string currentDirectory =
                    Path.GetDirectoryName(currentPath)
                        ?.Replace('\\', '/');

                if (!string.IsNullOrWhiteSpace(currentDirectory))
                {
                    directory = currentDirectory;
                }
            }

            string path = EditorUtility.SaveFilePanelInProject(
                "Create Local Notifications Config",
                "LocalNotificationsConfig",
                "asset",
                "Choose where to save the Local Notifications configuration.",
                directory);

            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            var configuration =
                CreateInstance<LocalNotificationsConfig>();
            AssetDatabase.CreateAsset(configuration, path);
            AssetDatabase.SaveAssets();
            RefreshNow();
            SelectConfiguration(configuration);
            Selection.activeObject = configuration;
            EditorGUIUtility.PingObject(configuration);
        }

        private void RefreshValidation()
        {
            _validationMessages.Clear();

            if (_configuration == null)
            {
                _validationMessages.Add("A Local Notifications Config is required.");
            }
            else
            {
                try
                {
                    _configuration.Validate();
                }
                catch (Exception exception)
                {
                    _validationMessages.Add(exception.Message);
                }
            }

            if (_iosAutomaticAuthorization)
            {
                _validationMessages.Add(
                    "Disable iOS Request Authorization on App Launch or use " +
                    "Repair Explicit Permission Policy.");
            }
        }

        private void OnProjectChanged()
        {
            ScheduleRefresh();
        }

        private void ScheduleRefresh()
        {
            _refreshDueTime =
                EditorApplication.timeSinceStartup +
                ProjectChangeDebounceSeconds;
            EditorApplication.update -= RefreshWhenDue;
            EditorApplication.update += RefreshWhenDue;
        }

        private UndoPropertyModification[] OnPostprocessModifications(UndoPropertyModification[] modifications)
        {
            if (modifications == null)
            {
                return modifications;
            }

            for (int index = 0; index < modifications.Length; index++)
            {
                UnityEngine.Object changed =
                    modifications[index].currentValue?.target;
                if (changed is LocalNotificationTemplate ||
                    changed is LocalNotificationsConfig)
                {
                    ScheduleRefresh();
                    break;
                }
            }

            return modifications;
        }

        private void RefreshWhenDue()
        {
            if (EditorApplication.timeSinceStartup < _refreshDueTime)
            {
                return;
            }

            EditorApplication.update -= RefreshWhenDue;
            RefreshNow();
        }

        private static bool IsEditorBusy()
        {
            return EditorUiProperty.IsAuthoringBusy();
        }
    }
}
