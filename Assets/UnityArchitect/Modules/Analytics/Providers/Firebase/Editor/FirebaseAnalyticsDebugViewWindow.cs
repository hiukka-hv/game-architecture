using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Analytics.Firebase.Editor
{
    internal sealed class FirebaseAnalyticsDebugViewWindow : EditorWindow
    {
        private const string MenuPath =
            "Tools/Unity Architect/Analytics/Firebase DebugView";
        private const string PreferencePrefix =
            "UnityArchitect.Analytics.Firebase.DebugView.";

        private bool _useUnityDefaults;
        private string _executable;
        private string _workingDirectory;
        private string _packageId;
        private string _deviceId;
        private string _enableArguments;
        private string _disableArguments;
        private string _statusArguments;
        private string _devicesArguments;
        private bool _showAdvanced;
        private bool _busy;
        private long _operationVersion;
        private bool _lastSucceeded;
        private string _resultMessage;
        private IReadOnlyList<
            FirebaseAnalyticsDebugModeController.Device> _devices =
            Array.Empty<FirebaseAnalyticsDebugModeController.Device>();
        private CancellationTokenSource _operationLifetime;
        private Vector2 _scroll;

        [MenuItem(MenuPath)]
        private static void Open()
        {
            FirebaseAnalyticsDebugViewWindow window =
                GetWindow<FirebaseAnalyticsDebugViewWindow>();
            window.titleContent = new GUIContent("Firebase DebugView");
            window.minSize = EditorUiMetrics.DefaultManagerMinSize;
            window.Show();
            window.Focus();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Firebase DebugView");
            minSize = EditorUiMetrics.DefaultManagerMinSize;
            _useUnityDefaults = EditorPrefs.GetBool(
                PreferencePrefix + "UseUnityDefaults",
                true);
            _executable = EditorPrefs.GetString(
                PreferencePrefix + "Executable",
                FirebaseAnalyticsDebugModeController
                    .ResolveUnityAdbExecutable());
            _workingDirectory = EditorPrefs.GetString(
                PreferencePrefix + "WorkingDirectory",
                string.Empty);
            _packageId = EditorPrefs.GetString(
                PreferencePrefix + "PackageId",
                FirebaseAnalyticsDebugModeController
                    .ResolveAndroidPackageId());
            _deviceId = EditorPrefs.GetString(
                PreferencePrefix + "DeviceId",
                string.Empty);
            _enableArguments = EditorPrefs.GetString(
                PreferencePrefix + "EnableArguments",
                FirebaseAnalyticsDebugModeController
                    .DefaultEnableArguments);
            _disableArguments = EditorPrefs.GetString(
                PreferencePrefix + "DisableArguments",
                FirebaseAnalyticsDebugModeController
                    .DefaultDisableArguments);
            _statusArguments = EditorPrefs.GetString(
                PreferencePrefix + "StatusArguments",
                FirebaseAnalyticsDebugModeController
                    .DefaultStatusArguments);
            _devicesArguments = EditorPrefs.GetString(
                PreferencePrefix + "DevicesArguments",
                FirebaseAnalyticsDebugModeController
                    .DefaultDevicesArguments);
        }

        private void OnDisable()
        {
            _operationVersion++;
            if (_operationLifetime == null)
            {
                return;
            }

            CancellationTokenSource lifetime = _operationLifetime;
            _operationLifetime = null;
            _busy = false;
            lifetime.Cancel();
            lifetime.Dispose();
        }

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.Space(EditorUiMetrics.OuterPadding);
            EditorUiLayout.DrawPageHeader(
                "Unity Architect Analytics",
                "Android device helper for Firebase Analytics DebugView. " +
                "Commands run only when a button is pressed and settings " +
                "are stored per machine, not in project assets.");

            bool editorBusy = _busy ||
                              EditorApplication.isCompiling ||
                              EditorApplication.isUpdating ||
                              EditorApplication.isPlayingOrWillChangePlaymode;
            using (new EditorGUI.DisabledScope(editorBusy))
            {
                DrawConnectionSettings();
                DrawDeviceSelector();
                DrawAdvancedSettings();
                DrawActions();
            }

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorGUILayout.HelpBox(
                "For iOS, launch the app with -FIRDebugEnabled to enable " +
                "DebugView and -FIRDebugDisabled to disable it. This " +
                "tool intentionally does not automate Xcode or a " +
                "connected iOS device.",
                MessageType.None);
            EditorGUILayout.EndScrollView();
            DrawResult();
        }

        private void DrawConnectionSettings()
        {
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorUiLayout.DrawSectionHeader("Connection");

            EditorGUI.BeginChangeCheck();
            _useUnityDefaults = EditorGUILayout.ToggleLeft(
                "Use Unity / environment ADB defaults",
                _useUnityDefaults);

            string executable = _useUnityDefaults
                ? FirebaseAnalyticsDebugModeController
                    .ResolveUnityAdbExecutable()
                : _executable;
            string packageId = _useUnityDefaults
                ? FirebaseAnalyticsDebugModeController
                    .ResolveAndroidPackageId()
                : _packageId;

            if (_useUnityDefaults)
            {
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.TextField(
                        "ADB Executable",
                        executable);
                    EditorGUILayout.TextField(
                        "Android Package ID",
                        packageId);
                }
            }
            else
            {
                _executable = EditorGUILayout.TextField(
                    new GUIContent(
                        "ADB Executable",
                        "Accepts adb, adb.exe, ./adb, or an absolute path."),
                    _executable);
                _workingDirectory = EditorGUILayout.TextField(
                    new GUIContent(
                        "Working Directory",
                        "Optional base directory, useful with ./adb."),
                    _workingDirectory);
                _packageId = EditorGUILayout.TextField(
                    new GUIContent(
                        "Android Package ID",
                        "Application ID installed on the target device."),
                    _packageId);
            }

            if (EditorGUI.EndChangeCheck())
            {
                SaveSettings();
            }
        }

        private void DrawDeviceSelector()
        {
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorUiLayout.DrawSectionHeader("Target Device");

            var labels = new string[_devices.Count + 1];
            labels[0] = "Any connected device";
            int selectedIndex = 0;
            for (int index = 0; index < _devices.Count; index++)
            {
                FirebaseAnalyticsDebugModeController.Device device =
                    _devices[index];
                labels[index + 1] = device.Id + " (" + device.State + ")";
                if (string.Equals(
                        device.Id,
                        _deviceId,
                        StringComparison.Ordinal))
                {
                    selectedIndex = index + 1;
                }
            }

            EditorGUI.BeginChangeCheck();
            selectedIndex = EditorGUILayout.Popup(
                "Device",
                selectedIndex,
                labels);
            if (EditorGUI.EndChangeCheck())
            {
                _deviceId = selectedIndex == 0
                    ? string.Empty
                    : _devices[selectedIndex - 1].Id;
                SaveSettings();
            }

            if (_devices.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "Refresh devices to select a specific target. Leaving " +
                    "this empty lets ADB use its default connected device.",
                    MessageType.None);
            }
        }

        private void DrawAdvancedSettings()
        {
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            _showAdvanced = EditorGUILayout.Foldout(
                _showAdvanced,
                "Command Templates — Advanced",
                true);
            if (!_showAdvanced)
            {
                return;
            }

            EditorGUILayout.HelpBox(
                "Templates are arguments passed directly to ADB without a " +
                "shell. Use {package} and optional {device} placeholders.",
                MessageType.None);

            EditorGUI.BeginChangeCheck();
            _enableArguments = EditorGUILayout.TextField(
                "Enable",
                _enableArguments);
            _disableArguments = EditorGUILayout.TextField(
                "Disable",
                _disableArguments);
            _statusArguments = EditorGUILayout.TextField(
                "Status",
                _statusArguments);
            _devicesArguments = EditorGUILayout.TextField(
                "List Devices",
                _devicesArguments);
            if (EditorGUI.EndChangeCheck())
            {
                SaveSettings();
            }

            if (EditorUiLayout.CompactButton(
                    "Reset Templates",
                    112f,
                    "Reset every ADB command template to its default."))
            {
                _enableArguments = FirebaseAnalyticsDebugModeController
                    .DefaultEnableArguments;
                _disableArguments = FirebaseAnalyticsDebugModeController
                    .DefaultDisableArguments;
                _statusArguments = FirebaseAnalyticsDebugModeController
                    .DefaultStatusArguments;
                _devicesArguments = FirebaseAnalyticsDebugModeController
                    .DefaultDevicesArguments;
                SaveSettings();
            }
        }

        private void DrawActions()
        {
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorUiLayout.DrawSectionHeader("Actions");

            string packageId = ActivePackageId;
            string workingDirectory = _useUnityDefaults
                ? string.Empty
                : _workingDirectory;
            bool executableAvailable =
                FirebaseAnalyticsDebugModeController
                    .IsExplicitExecutableAvailable(
                        ActiveExecutable,
                        workingDirectory);

            using (new EditorGUI.DisabledScope(!executableAvailable))
            {
                EditorGUILayout.BeginHorizontal();
                if (EditorUiLayout.CompactButton(
                        "Refresh",
                        EditorUiMetrics.StandardActionWidth,
                        "Refresh the connected Android device list."))
                {
                    RunDevicesCommand();
                }

                if (EditorUiLayout.CompactButton(
                        "Status",
                        EditorUiMetrics.StandardActionWidth,
                        "Check Firebase DebugView status."))
                {
                    RunStatusCommand();
                }

                EditorGUILayout.EndHorizontal();

                using (new EditorGUI.DisabledScope(
                           string.IsNullOrWhiteSpace(packageId)))
                {
                    EditorGUILayout.BeginHorizontal();
                    if (EditorUiLayout.CompactButton(
                            "Enable",
                            EditorUiMetrics.StandardActionWidth,
                            "Enable Firebase Analytics DebugView."))
                    {
                        RunCommand(
                            "Enable DebugView",
                            _enableArguments,
                            packageId);
                    }

                    if (EditorUiLayout.CompactButton(
                            "Disable",
                            EditorUiMetrics.StandardActionWidth,
                            "Disable Firebase Analytics DebugView."))
                    {
                        RunCommand(
                            "Disable DebugView",
                            _disableArguments,
                            packageId);
                    }

                    EditorGUILayout.EndHorizontal();
                }
            }

            if (!executableAvailable)
            {
                EditorGUILayout.HelpBox(
                    "ADB executable was not found. Use Unity defaults or " +
                    "enter a valid executable and working directory.",
                    MessageType.Error);
            }

            if (string.IsNullOrWhiteSpace(packageId))
            {
                EditorGUILayout.HelpBox(
                    "Android Package ID is required to enable DebugView.",
                    MessageType.Warning);
            }

            FirebaseAnalyticsDebugModeController.Command preview =
                CreateCommand(_enableArguments, packageId);
            EditorGUILayout.SelectableLabel(
                preview.ToString(),
                EditorStyles.textField,
                GUILayout.Height(EditorGUIUtility.singleLineHeight));
        }

        private void DrawResult()
        {
            if (_busy)
            {
                EditorUiLayout.DrawStatus("Running ADB command...");
                return;
            }

            if (!string.IsNullOrWhiteSpace(_resultMessage) &&
                !_lastSucceeded)
            {
                EditorGUILayout.HelpBox(
                    _resultMessage,
                    MessageType.Error);
                return;
            }

            EditorUiLayout.DrawStatus(_resultMessage);
        }

        private async void RunDevicesCommand()
        {
            long version = _operationVersion + 1;
            FirebaseAnalyticsDebugModeController.Result result =
                await ExecuteAsync(
                    "Refresh devices",
                    _devicesArguments,
                    string.Empty);
            if (!result.Succeeded || this == null || version != _operationVersion)
            {
                return;
            }

            _devices = FirebaseAnalyticsDebugModeController.ParseDevices(
                result.Output);
            _resultMessage = _devices.Count == 0
                ? "No ADB devices reported."
                : $"Found {_devices.Count} ADB device(s).";
            Repaint();
        }

        private async void RunStatusCommand()
        {
            long version = _operationVersion + 1;
            string packageId = ActivePackageId;
            FirebaseAnalyticsDebugModeController.Result result =
                await ExecuteAsync(
                    "Check DebugView status",
                    _statusArguments,
                    packageId);
            if (!result.Succeeded || this == null || version != _operationVersion)
            {
                return;
            }

            string value = result.Output.Trim();
            if (string.Equals(
                    value,
                    packageId,
                    StringComparison.Ordinal))
            {
                _resultMessage =
                    "DebugView is enabled for " + packageId + ".";
            }
            else if (string.IsNullOrEmpty(value) || value == ".none.")
            {
                _resultMessage = "DebugView is disabled.";
            }
            else
            {
                _resultMessage =
                    "DebugView currently targets " + value + ".";
            }

            Repaint();
        }

        private async void RunCommand(
            string action,
            string arguments,
            string packageId)
        {
            await ExecuteAsync(action, arguments, packageId);
        }

        private async Task<
            FirebaseAnalyticsDebugModeController.Result> ExecuteAsync(
            string action,
            string arguments,
            string packageId)
        {
            _operationVersion++;
            _operationLifetime?.Cancel();
            _operationLifetime?.Dispose();
            var lifetime = new CancellationTokenSource();
            _operationLifetime = lifetime;
            _busy = true;
            _resultMessage = string.Empty;
            Repaint();

            FirebaseAnalyticsDebugModeController.Result result;
            try
            {
                FirebaseAnalyticsDebugModeController.Command command =
                    CreateCommand(arguments, packageId);
                result = await FirebaseAnalyticsDebugModeController
                    .ExecuteAsync(
                        command,
                        lifetime.Token);
                if (this == null || !ReferenceEquals(_operationLifetime, lifetime))
                {
                    return FirebaseAnalyticsDebugModeController.Result.Failure("ADB command superseded.");
                }

                _lastSucceeded = result.Succeeded;
                _resultMessage = action + ": " + result.Message;
            }
            catch (Exception exception)
            {
                result = FirebaseAnalyticsDebugModeController.Result.Failure(
                    exception is OperationCanceledException ? "ADB command cancelled." : exception.Message);
                if (this != null && ReferenceEquals(_operationLifetime, lifetime))
                {
                    _lastSucceeded = false;
                    _resultMessage = action + ": " + result.Message;
                }
            }
            finally
            {
                if (ReferenceEquals(_operationLifetime, lifetime))
                {
                    _operationLifetime = null;
                    lifetime.Dispose();
                    _busy = false;
                    if (this != null)
                    {
                        Repaint();
                    }
                }
            }

            return result;
        }

        private FirebaseAnalyticsDebugModeController.Command CreateCommand(
            string arguments,
            string packageId)
        {
            return FirebaseAnalyticsDebugModeController.CreateCommand(
                ActiveExecutable,
                _useUnityDefaults ? string.Empty : _workingDirectory,
                arguments,
                packageId,
                _deviceId);
        }

        private string ActiveExecutable => _useUnityDefaults
            ? FirebaseAnalyticsDebugModeController.ResolveUnityAdbExecutable()
            : _executable;

        private string ActivePackageId => _useUnityDefaults
            ? FirebaseAnalyticsDebugModeController.ResolveAndroidPackageId()
            : _packageId;

        private void SaveSettings()
        {
            EditorPrefs.SetBool(
                PreferencePrefix + "UseUnityDefaults",
                _useUnityDefaults);
            EditorPrefs.SetString(
                PreferencePrefix + "Executable",
                _executable ?? string.Empty);
            EditorPrefs.SetString(
                PreferencePrefix + "WorkingDirectory",
                _workingDirectory ?? string.Empty);
            EditorPrefs.SetString(
                PreferencePrefix + "PackageId",
                _packageId ?? string.Empty);
            EditorPrefs.SetString(
                PreferencePrefix + "DeviceId",
                _deviceId ?? string.Empty);
            EditorPrefs.SetString(
                PreferencePrefix + "EnableArguments",
                _enableArguments ?? string.Empty);
            EditorPrefs.SetString(
                PreferencePrefix + "DisableArguments",
                _disableArguments ?? string.Empty);
            EditorPrefs.SetString(
                PreferencePrefix + "StatusArguments",
                _statusArguments ?? string.Empty);
            EditorPrefs.SetString(
                PreferencePrefix + "DevicesArguments",
                _devicesArguments ?? string.Empty);
        }
    }
}
