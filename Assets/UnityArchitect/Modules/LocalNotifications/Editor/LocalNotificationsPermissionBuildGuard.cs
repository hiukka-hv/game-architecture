using Unity.Notifications;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace UnityArchitect.Platforms.Unity.LocalNotifications.Editor
{
    internal sealed class LocalNotificationsPermissionBuildGuard :
        IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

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
    }
}
