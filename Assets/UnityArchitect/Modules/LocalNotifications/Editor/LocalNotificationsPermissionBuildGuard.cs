using Unity.Notifications;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.LocalNotifications.Editor
{
    [InitializeOnLoad]
    internal sealed class LocalNotificationsPermissionBuildGuard :
        IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        static LocalNotificationsPermissionBuildGuard()
        {
            EditorApplication.delayCall -= ApplyExplicitPermissionPolicy;
            EditorApplication.delayCall += ApplyExplicitPermissionPolicy;
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            if (NotificationSettings.iOSSettings
                .RequestAuthorizationOnAppLaunch)
            {
                throw new BuildFailedException(
                    "Local Notifications requires explicit permission. " +
                    "Disable 'Request Authorization on App Launch' under " +
                    "Project Settings > Mobile Notifications and request " +
                    "permission through ILocalNotificationService instead.");
            }
        }

        private static void ApplyExplicitPermissionPolicy()
        {
            if (!NotificationSettings.iOSSettings
                .RequestAuthorizationOnAppLaunch)
            {
                return;
            }

            NotificationSettings.iOSSettings
                .RequestAuthorizationOnAppLaunch = false;
            Debug.Log(
                "Local Notifications disabled iOS automatic authorization " +
                "on app launch. Permission remains feature-owned and explicit.");
        }
    }
}
