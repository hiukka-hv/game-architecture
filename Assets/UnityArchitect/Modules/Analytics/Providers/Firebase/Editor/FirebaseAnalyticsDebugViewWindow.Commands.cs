using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Analytics.Firebase.Editor
{
    internal sealed partial class FirebaseAnalyticsDebugViewWindow : EditorWindow
    {
        private async void RunDevicesCommand()
        {
            long version = _operationVersion + 1;
            FirebaseAnalyticsDebugModeController.Result result =
                await ExecuteAsync("Refresh devices", _devicesArguments, string.Empty);
            if (!result.Succeeded || this == null || version != _operationVersion)
            {
                return;
            }

            _devices = FirebaseAnalyticsDebugModeController.ParseDevices(result.Output);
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
                await ExecuteAsync("Check DebugView status", _statusArguments, packageId);
            if (!result.Succeeded || this == null || version != _operationVersion)
            {
                return;
            }

            string value = result.Output.Trim();
            if (string.Equals(value, packageId, StringComparison.Ordinal))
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

        private async void RunCommand(string action, string arguments, string packageId)
        {
            await ExecuteAsync(action, arguments, packageId);
        }

        private FirebaseAnalyticsDebugModeController.Command CreateCommand(string arguments, string packageId)
        {
            return FirebaseAnalyticsDebugModeController.CreateCommand(
                ActiveExecutable,
                _useUnityDefaults ? string.Empty : _workingDirectory,
                arguments,
                packageId,
                _deviceId);
        }
    }
}
