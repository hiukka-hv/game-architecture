using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Analytics.Firebase.Editor
{
    internal sealed partial class FirebaseAnalyticsDebugViewWindow : EditorWindow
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
            _useUnityDefaults = EditorPrefs.GetBool(PreferencePrefix + "UseUnityDefaults", true);
            _executable = EditorPrefs.GetString(
                PreferencePrefix + "Executable",
                FirebaseAnalyticsDebugModeController
                    .ResolveUnityAdbExecutable());
            _workingDirectory = EditorPrefs.GetString(PreferencePrefix + "WorkingDirectory", string.Empty);
            _packageId = EditorPrefs.GetString(
                PreferencePrefix + "PackageId",
                FirebaseAnalyticsDebugModeController
                    .ResolveAndroidPackageId());
            _deviceId = EditorPrefs.GetString(PreferencePrefix + "DeviceId", string.Empty);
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
            using (EditorUiPage.Page())
            {
                DrawWindow();
            }
        }

        private void DrawWindow()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorUiLayout.DrawPageHeader(
                "Unity Architect Analytics",
                "Android device helper for Firebase Analytics DebugView. " +
                "Commands run only when a button is pressed and settings " +
                "are stored per machine, not in project assets.");

            bool editorBusy = _busy ||
                              EditorUiProperty.IsAuthoringBusy();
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

        private void DrawActions()
        {
            using (EditorUiPage.Card("Actions"))
            {
                string packageId = ActivePackageId;
                string workingDirectory = _useUnityDefaults
                    ? string.Empty
                    : _workingDirectory;
                bool executableAvailable =
                    FirebaseAnalyticsDebugModeController
                        .IsExplicitExecutableAvailable(ActiveExecutable, workingDirectory);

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

                    using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(packageId)))
                    {
                        EditorGUILayout.BeginHorizontal();
                        if (EditorUiLayout.CompactButton(
                                "Enable",
                                EditorUiMetrics.StandardActionWidth,
                                "Enable Firebase Analytics DebugView."))
                        {
                            RunCommand("Enable DebugView", _enableArguments, packageId);
                        }

                        if (EditorUiLayout.CompactButton(
                                "Disable",
                                EditorUiMetrics.StandardActionWidth,
                                "Disable Firebase Analytics DebugView."))
                        {
                            RunCommand("Disable DebugView", _disableArguments, packageId);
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
                    EditorGUILayout.HelpBox("Android Package ID is required to enable DebugView.", MessageType.Warning);
                }

                FirebaseAnalyticsDebugModeController.Command preview =
                    CreateCommand(_enableArguments, packageId);
                EditorGUILayout.SelectableLabel(
                    preview.ToString(),
                    EditorStyles.textField,
                    GUILayout.Height(EditorGUIUtility.singleLineHeight));
            }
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
                EditorGUILayout.HelpBox(_resultMessage, MessageType.Error);
                return;
            }

            EditorUiLayout.DrawStatus(_resultMessage);
        }

        private async Task<
            FirebaseAnalyticsDebugModeController.Result> ExecuteAsync(string action, string arguments, string packageId)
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
                    .ExecuteAsync(command, lifetime.Token);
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

        private string ActiveExecutable => _useUnityDefaults
            ? FirebaseAnalyticsDebugModeController.ResolveUnityAdbExecutable()
            : _executable;

        private string ActivePackageId => _useUnityDefaults
            ? FirebaseAnalyticsDebugModeController.ResolveAndroidPackageId()
            : _packageId;

        private void SaveSettings()
        {
            EditorPrefs.SetBool(PreferencePrefix + "UseUnityDefaults", _useUnityDefaults);
            EditorPrefs.SetString(PreferencePrefix + "Executable", _executable ?? string.Empty);
            EditorPrefs.SetString(PreferencePrefix + "WorkingDirectory", _workingDirectory ?? string.Empty);
            EditorPrefs.SetString(PreferencePrefix + "PackageId", _packageId ?? string.Empty);
            EditorPrefs.SetString(PreferencePrefix + "DeviceId", _deviceId ?? string.Empty);
            EditorPrefs.SetString(PreferencePrefix + "EnableArguments", _enableArguments ?? string.Empty);
            EditorPrefs.SetString(PreferencePrefix + "DisableArguments", _disableArguments ?? string.Empty);
            EditorPrefs.SetString(PreferencePrefix + "StatusArguments", _statusArguments ?? string.Empty);
            EditorPrefs.SetString(PreferencePrefix + "DevicesArguments", _devicesArguments ?? string.Empty);
        }
    }
}
