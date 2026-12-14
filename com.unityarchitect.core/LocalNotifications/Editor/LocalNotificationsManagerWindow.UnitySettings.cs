using System.IO;
using Unity.Notifications;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.LocalNotifications.Editor
{
    public sealed partial class LocalNotificationsManagerWindow : EditorWindow
    {
        private void DrawUnityPackageSettings()
        {
            using (EditorUiPage.Card("Unity Mobile Notifications"))
            {
                if (_iosAutomaticAuthorization)
                {
                    EditorGUILayout.HelpBox(
                        "iOS Request Authorization on App Launch is enabled. " +
                        "This bypasses the explicit ILocalNotificationService " +
                        "permission flow and blocks builds.",
                        MessageType.Error);

                    using (new EditorGUI.DisabledScope(IsEditorBusy()))
                    {
                        if (EditorUiLayout.PrimaryButton("Repair Explicit Permission Policy"))
                        {
                            RepairExplicitPermissionPolicy();
                        }
                    }
                }
                else
                {
                    EditorUiPage.Hint(
                        "The OS permission prompt is requested only through " +
                        "ILocalNotificationService.RequestAuthorizationAsync().");
                }

                EditorGUI.BeginChangeCheck();
                bool reschedule = EditorGUILayout.Toggle(RescheduleContent, _androidRescheduleOnRestart);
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
                    useCustomActivity = EditorGUILayout.Toggle("Use Custom Activity", useCustomActivity);
                    using (new EditorGUI.DisabledScope(!useCustomActivity))
                    {
                        customActivity = EditorGUILayout.TextField("Activity Class", customActivity ?? string.Empty);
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
                    using (new EditorGUI.DisabledScope(!_unitySettingsDirty || IsEditorBusy()))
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
                        using (new EditorGUI.DisabledScope(!_unitySettingsDirty || IsEditorBusy()))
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
    }
}
