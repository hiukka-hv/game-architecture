using System;
using System.Collections.Generic;
using System.IO;
using Unity.Notifications;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.LocalNotifications.Editor
{
    public sealed class LocalNotificationsManagerWindow : EditorWindow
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
                GetWindow<LocalNotificationsManagerWindow>(
                    "Local Notifications Manager");
            window.minSize = new Vector2(620f, 480f);
        }

        public static void Open(LocalNotificationsConfig configuration)
        {
            LocalNotificationsManagerWindow window =
                GetWindow<LocalNotificationsManagerWindow>(
                    "Local Notifications Manager");
            window.minSize = new Vector2(620f, 480f);
            window.SelectConfiguration(configuration);
        }

        public static void Open(LocalNotificationTemplate template)
        {
            LocalNotificationsManagerWindow window =
                GetWindow<LocalNotificationsManagerWindow>(
                    "Local Notifications Manager");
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
            _selectedTab = (ManagerTab)GUILayout.Toolbar(
                (int)_selectedTab,
                ManagerTabs,
                ManagerToolbarOptions);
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
                using (new EditorGUILayout.HorizontalScope(
                           EditorStyles.toolbar))
                {
                    GUILayout.Label("Configuration");
                    GUILayout.FlexibleSpace();
                    DrawCreateConfigurationButton();
                    DrawRefreshButton();
                }

                using (new EditorGUILayout.HorizontalScope(
                           EditorStyles.toolbar))
                {
                    DrawConfigurationSelector();
                    DrawPingConfigurationButton();
                }
                return;
            }

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label(
                    "Configuration",
                    ConfigurationLabelOptions);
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
                EditorGUILayout.LabelField(
                    "Configuration",
                    _configuration == null
                        ? "Missing"
                        : _configuration.name);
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
                EditorGUILayout.LabelField(
                    "Android Icons",
                    "Unity Mobile Notifications Settings");
            }
        }

        private void DrawConfiguration()
        {
            _serializedConfiguration.Update();

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorUiLayout.DrawSectionHeader("Notification Configuration");

            using (new EditorGUI.DisabledScope(IsEditorBusy()))
            {
                EditorGUILayout.PropertyField(
                    _serializedConfiguration.FindProperty("registryKey"));

                EditorGUILayout.Space(4f);
                EditorUiLayout.DrawSectionHeader("Android Channel");
                EditorGUILayout.PropertyField(
                    _serializedConfiguration.FindProperty(
                        "androidChannelId"));
                EditorGUILayout.PropertyField(
                    _serializedConfiguration.FindProperty(
                        "androidChannelName"));
                EditorGUILayout.PropertyField(
                    _serializedConfiguration.FindProperty(
                        "androidChannelDescription"));

                EditorGUILayout.Space(4f);
                EditorUiLayout.DrawSectionHeader("Presentation");
                EditorGUILayout.PropertyField(
                    _serializedConfiguration.FindProperty("alert"));
                EditorGUILayout.PropertyField(
                    _serializedConfiguration.FindProperty("badge"));
                EditorGUILayout.PropertyField(
                    _serializedConfiguration.FindProperty("sound"));
                EditorGUILayout.PropertyField(
                    _serializedConfiguration.FindProperty("vibrate"));
            }

            if (_serializedConfiguration.ApplyModifiedProperties())
            {
                EditorUtility.SetDirty(_configuration);
                RefreshValidation();
            }
        }

        private void DrawUnityPackageSettings()
        {
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorUiLayout.DrawSectionHeader("Unity Mobile Notifications");

            if (_iosAutomaticAuthorization)
            {
                EditorGUILayout.HelpBox(
                    "iOS Request Authorization on App Launch is enabled. " +
                    "This bypasses the explicit ILocalNotificationService " +
                    "permission flow and blocks builds.",
                    MessageType.Error);

                using (new EditorGUI.DisabledScope(IsEditorBusy()))
                {
                    if (EditorUiLayout.PrimaryButton(
                            "Repair Explicit Permission Policy"))
                    {
                        RepairExplicitPermissionPolicy();
                    }
                }
            }
            else
            {
                EditorGUILayout.HelpBox(
                    "The OS permission prompt is requested only through " +
                    "ILocalNotificationService.RequestAuthorizationAsync().",
                    MessageType.Info);
            }

            EditorGUI.BeginChangeCheck();
            bool reschedule = EditorGUILayout.Toggle(
                RescheduleContent,
                _androidRescheduleOnRestart);
            AndroidExactSchedulingOption exactScheduling =
                (AndroidExactSchedulingOption)EditorGUILayout.EnumFlagsField(
                    ExactSchedulingContent,
                    _androidExactScheduling);

            if (EditorGUI.EndChangeCheck())
            {
                _androidRescheduleOnRestart = reschedule;
                _androidExactScheduling = exactScheduling;
                _unitySettingsDirty = true;
            }

            _showAdvancedUnitySettings = EditorGUILayout.Foldout(
                _showAdvancedUnitySettings,
                "Advanced Android Settings",
                true);

            bool useCustomActivity = _androidUseCustomActivity;
            string customActivity = _androidCustomActivity;

            if (_showAdvancedUnitySettings)
            {
                EditorGUI.BeginChangeCheck();
                EditorGUI.indentLevel++;
                useCustomActivity = EditorGUILayout.Toggle(
                    "Use Custom Activity",
                    useCustomActivity);
                using (new EditorGUI.DisabledScope(!useCustomActivity))
                {
                    customActivity = EditorGUILayout.TextField(
                        "Activity Class",
                        customActivity ?? string.Empty);
                }
                EditorGUI.indentLevel--;

                if (EditorGUI.EndChangeCheck())
                {
                    _androidUseCustomActivity = useCustomActivity;
                    _androidCustomActivity = customActivity;
                    _unitySettingsDirty = true;
                }
            }

            if (_androidExactScheduling !=
                (AndroidExactSchedulingOption)0)
            {
                EditorGUILayout.HelpBox(
                    "Exact alarms add Android permissions and are restricted " +
                    "by Google Play policy. Keep this disabled unless exact " +
                    "delivery is essential to the app.",
                    MessageType.Warning);
            }

            if (EditorGUIUtility.currentViewWidth < 420f)
            {
                using (new EditorGUI.DisabledScope(
                           !_unitySettingsDirty || IsEditorBusy()))
                {
                    if (EditorUiLayout.CompactButton(
                            "Apply",
                            EditorUiMetrics.StandardActionWidth,
                            "Apply Local Notifications settings to Unity."))
                    {
                        ApplyUnitySettings();
                    }
                }

                if (EditorUiLayout.CompactButton(
                        "Settings",
                        EditorUiMetrics.StandardActionWidth,
                        "Open Unity Mobile Notifications settings."))
                {
                    SettingsService.OpenProjectSettings(UnitySettingsPath);
                }
            }
            else
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(
                               !_unitySettingsDirty || IsEditorBusy()))
                    {
                        if (EditorUiLayout.CompactButton(
                                "Apply",
                                EditorUiMetrics.StandardActionWidth,
                                "Apply Local Notifications settings to Unity."))
                        {
                            ApplyUnitySettings();
                        }
                    }

                    if (EditorUiLayout.CompactButton(
                            "Settings",
                            EditorUiMetrics.StandardActionWidth,
                            "Open Unity Mobile Notifications settings."))
                    {
                        SettingsService.OpenProjectSettings(UnitySettingsPath);
                    }
                }
            }

            EditorGUILayout.HelpBox(
                "Add Android Small and Large Icons in Unity's Mobile " +
                "Notifications settings. Small icons must use a monochrome " +
                "alpha silhouette; iOS uses the application icon.",
                MessageType.None);
        }

        private void DrawNotifications()
        {
            if (EditorGUIUtility.currentViewWidth < 420f)
            {
                using (new EditorGUILayout.HorizontalScope(
                           EditorStyles.toolbar))
                {
                    GUILayout.Label(_templateCountContent);
                    GUILayout.FlexibleSpace();
                    DrawCreateTemplateButton();
                    DrawRefreshButton();
                }

                using (new EditorGUILayout.HorizontalScope(
                           EditorStyles.toolbar))
                {
                    DrawTemplateSearch();
                    DrawPingTemplateButton();
                }
            }
            else
            {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label(
                    _templateCountContent,
                    TemplateLabelOptions);
                DrawTemplateSearch();
                DrawCreateTemplateButton();
                DrawPingTemplateButton();
                DrawRefreshButton();
            }
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorUiLayout.DrawSectionHeader("Notification Authoring");
                EditorGUILayout.LabelField(
                    "Create",
                    "Daily, Delayed, Scheduled, or Runtime");
                EditorGUILayout.LabelField(
                    "Runtime Loading",
                    "Direct references only (no catalog scan)");
            }

            bool templateChanged = _notificationListGUI.Draw(
                _templates,
                _templateSearch,
                _groupKeys,
                _templateValidationById,
                IsEditorBusy());
            SynchronizeSelectedTemplate();
            if (templateChanged)
            {
                RefreshTemplateValidation();
                Repaint();
            }

            DrawTemplateValidation();
        }

        private void DrawTemplateSearch()
        {
            _toolbarSearchStyle ??=
                GUI.skin.FindStyle("ToolbarSearchTextField") ??
                EditorStyles.toolbarTextField;
            _templateSearch = GUILayout.TextField(
                _templateSearch ?? string.Empty,
                _toolbarSearchStyle);
        }

        private void DrawCreateTemplateButton()
        {
            using (new EditorGUI.DisabledScope(IsEditorBusy()))
            {
                if (EditorUiLayout.ToolbarButton(
                        "Add",
                        EditorUiMetrics.CompactActionWidth,
                        "Create a notification template."))
                {
                    CreateTemplate();
                }
            }
        }

        private void DrawPingTemplateButton()
        {
            using (new EditorGUI.DisabledScope(
                       _notificationListGUI.SelectedTemplate == null))
            {
                if (EditorUiLayout.ToolbarButton(
                        "Ping",
                        EditorUiMetrics.CompactActionWidth,
                        "Reveal the selected notification template."))
                {
                    LocalNotificationTemplate selected =
                        _notificationListGUI.SelectedTemplate;
                    Selection.activeObject = selected;
                    EditorGUIUtility.PingObject(selected);
                }
            }
        }

        private void DrawTemplateValidation()
        {
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorUiLayout.DrawSectionHeader("Notification Validation");

            if (_templateValidationMessages.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "All discovered notification templates have valid, unique " +
                    "logical IDs.",
                    MessageType.Info);
                return;
            }

            for (int index = 0;
                 index < _templateValidationMessages.Count;
                 index++)
            {
                EditorGUILayout.HelpBox(
                    _templateValidationMessages[index],
                    MessageType.Error);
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
                EditorGUILayout.HelpBox(
                    _validationMessages[index],
                    MessageType.Error);
            }
        }

        private void RefreshNow()
        {
            string[] guids = AssetDatabase.FindAssets(
                "t:LocalNotificationsConfig");
            var configurations = new List<LocalNotificationsConfig>();

            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index]);
                LocalNotificationsConfig configuration =
                    AssetDatabase.LoadAssetAtPath<LocalNotificationsConfig>(
                        path);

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
                SelectConfiguration(
                    _configurations.Length == 0
                        ? null
                        : _configurations[0]);
            }
            else
            {
                _serializedConfiguration =
                    new SerializedObject(_configuration);
            }

            string[] templateGuids = AssetDatabase.FindAssets(
                "t:LocalNotificationTemplate");
            var templates = new List<LocalNotificationTemplate>();

            for (int index = 0; index < templateGuids.Length; index++)
            {
                string path =
                    AssetDatabase.GUIDToAssetPath(templateGuids[index]);
                LocalNotificationTemplate template =
                    AssetDatabase.LoadAssetAtPath<LocalNotificationTemplate>(
                        path);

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
                SelectTemplate(
                    _templates.Length == 0 ? null : _templates[0]);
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

        private void SelectConfiguration(
            LocalNotificationsConfig configuration)
        {
            _configuration = configuration;
            _serializedConfiguration = configuration == null
                ? null
                : new SerializedObject(configuration);
            RefreshValidation();
            Repaint();
        }

        private void SelectTemplate(LocalNotificationTemplate template)
        {
            _selectedTemplate = template;
            _notificationListGUI.Select(template);
            RefreshTemplateValidation();
            Repaint();
        }

        private void SynchronizeSelectedTemplate()
        {
            _selectedTemplate = _notificationListGUI.SelectedTemplate;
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

        private void CreateTemplate()
        {
            LocalNotificationTemplateAssetUtility.ShowCreateMenu(
                _selectedTemplate != null
                    ? _selectedTemplate
                    : _configuration,
                template =>
                {
                    RefreshNow();
                    SelectTemplate(template);
                    _notificationListGUI.Select(template, true);
                    Selection.activeObject = template;
                });
        }

        private void RefreshValidation()
        {
            _validationMessages.Clear();

            if (_configuration == null)
            {
                _validationMessages.Add(
                    "A Local Notifications Config is required.");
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

        private void RefreshTemplateValidation()
        {
            _templateValidationMessages.Clear();
            _templateValidationById.Clear();
            var ownersById = new Dictionary<
                string,
                LocalNotificationTemplate>(StringComparer.Ordinal);
            var groups = new SortedSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < _templates.Length; index++)
            {
                LocalNotificationTemplate template = _templates[index];
                string path = AssetDatabase.GetAssetPath(template);
                if (!string.IsNullOrWhiteSpace(template.Group))
                {
                    groups.Add(template.Group.Trim());
                }

                try
                {
                    template.Validate();
                }
                catch (Exception exception)
                {
                    string message = $"{path}: {exception.Message}";
                    _templateValidationMessages.Add(message);
                    _templateValidationById[template.GetInstanceID()] =
                        exception.Message;
                    continue;
                }

                string id = template.NotificationId;
                if (ownersById.TryGetValue(
                        id,
                        out LocalNotificationTemplate owner))
                {
                    string message =
                        $"Duplicate notification ID '{id}' in " +
                        $"'{AssetDatabase.GetAssetPath(owner)}' and '{path}'. " +
                        "Reference one shared template or assign a unique ID.";
                    _templateValidationMessages.Add(message);
                    _templateValidationById[template.GetInstanceID()] =
                        $"Duplicate notification ID '{id}'.";
                    _templateValidationById[owner.GetInstanceID()] =
                        $"Duplicate notification ID '{id}'.";
                }
                else
                {
                    ownersById.Add(id, template);
                }
            }

            _groupKeys = new string[groups.Count];
            groups.CopyTo(_groupKeys);
        }

        private bool MatchesTemplateSearch(
            LocalNotificationTemplate template)
        {
            if (template == null ||
                string.IsNullOrWhiteSpace(_templateSearch))
            {
                return template != null;
            }

            string search = _templateSearch.Trim();
            return template.name.IndexOf(
                       search,
                       StringComparison.OrdinalIgnoreCase) >= 0 ||
                   template.NotificationId.IndexOf(
                       search,
                       StringComparison.OrdinalIgnoreCase) >= 0 ||
                   template.DefaultTitle.IndexOf(
                       search,
                       StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void ReadUnitySettings()
        {
            _iosAutomaticAuthorization =
                NotificationSettings.iOSSettings
                    .RequestAuthorizationOnAppLaunch;
            _androidRescheduleOnRestart =
                NotificationSettings.AndroidSettings
                    .RescheduleOnDeviceRestart;
            _androidExactScheduling =
                NotificationSettings.AndroidSettings
                    .ExactSchedulingOption;
            _androidUseCustomActivity =
                NotificationSettings.AndroidSettings.UseCustomActivity;
            _androidCustomActivity =
                NotificationSettings.AndroidSettings.CustomActivityString;
            _unitySettingsDirty = false;
        }

        private void ApplyUnitySettings()
        {
            NotificationSettings.AndroidSettings
                .RescheduleOnDeviceRestart = _androidRescheduleOnRestart;
            NotificationSettings.AndroidSettings
                .ExactSchedulingOption = _androidExactScheduling;
            NotificationSettings.AndroidSettings.UseCustomActivity =
                _androidUseCustomActivity;
            NotificationSettings.AndroidSettings.CustomActivityString =
                string.IsNullOrWhiteSpace(_androidCustomActivity)
                    ? "com.unity3d.player.UnityPlayerActivity"
                    : _androidCustomActivity.Trim();
            ReadUnitySettings();
            RefreshValidation();
        }

        private void RepairExplicitPermissionPolicy()
        {
            NotificationSettings.iOSSettings
                .RequestAuthorizationOnAppLaunch = false;
            ReadUnitySettings();
            RefreshValidation();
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

        private UndoPropertyModification[] OnPostprocessModifications(
            UndoPropertyModification[] modifications)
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
            return EditorApplication.isPlayingOrWillChangePlaymode ||
                   EditorApplication.isCompiling ||
                   EditorApplication.isUpdating;
        }
    }
}
