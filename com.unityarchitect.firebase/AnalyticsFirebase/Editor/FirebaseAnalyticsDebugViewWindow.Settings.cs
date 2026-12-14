using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Analytics.Firebase.Editor
{
    internal sealed partial class FirebaseAnalyticsDebugViewWindow : EditorWindow
    {
        private void DrawConnectionSettings()
        {
            using (EditorUiPage.Card("Connection"))
            {
                EditorGUI.BeginChangeCheck();
                _useUnityDefaults = EditorGUILayout.ToggleLeft("Use Unity / environment ADB defaults", _useUnityDefaults);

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
                        EditorGUILayout.TextField("ADB Executable", executable);
                        EditorGUILayout.TextField("Android Package ID", packageId);
                    }
                }
                else
                {
                    _executable = EditorGUILayout.TextField(
                        new GUIContent("ADB Executable", "Accepts adb, adb.exe, ./adb, or an absolute path."),
                        _executable);
                    _workingDirectory = EditorGUILayout.TextField(
                        new GUIContent("Working Directory", "Optional base directory, useful with ./adb."),
                        _workingDirectory);
                    _packageId = EditorGUILayout.TextField(
                        new GUIContent("Android Package ID", "Application ID installed on the target device."),
                        _packageId);
                }

                if (EditorGUI.EndChangeCheck())
                {
                    SaveSettings();
                }
            }
        }

        private void DrawDeviceSelector()
        {
            using (EditorUiPage.Card("Target Device"))
            {
                var labels = new string[_devices.Count + 1];
                labels[0] = "Any connected device";
                int selectedIndex = 0;
                for (int index = 0; index < _devices.Count; index++)
                {
                    FirebaseAnalyticsDebugModeController.Device device =
                        _devices[index];
                    labels[index + 1] = device.Id + " (" + device.State + ")";
                    if (string.Equals(device.Id, _deviceId, StringComparison.Ordinal))
                    {
                        selectedIndex = index + 1;
                    }
                }

                EditorGUI.BeginChangeCheck();
                selectedIndex = EditorGUILayout.Popup("Device", selectedIndex, labels);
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
        }

        private void DrawAdvancedSettings()
        {
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            _showAdvanced = EditorGUILayout.Foldout(_showAdvanced, "Command Templates — Advanced", true);
            if (!_showAdvanced)
            {
                return;
            }

            EditorGUILayout.HelpBox(
                "Templates are arguments passed directly to ADB without a " +
                "shell. Use {package} and optional {device} placeholders.",
                MessageType.None);

            EditorGUI.BeginChangeCheck();
            _enableArguments = EditorGUILayout.TextField("Enable", _enableArguments);
            _disableArguments = EditorGUILayout.TextField("Disable", _disableArguments);
            _statusArguments = EditorGUILayout.TextField("Status", _statusArguments);
            _devicesArguments = EditorGUILayout.TextField("List Devices", _devicesArguments);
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
    }
}
