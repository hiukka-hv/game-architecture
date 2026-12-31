using System.Collections.Generic;
using System.Linq;
using AdjustSdk;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace UnityArchitect.Platforms.Unity.Adjust.Editor
{
    internal sealed class AdjustTrackingPermissionBuildCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS)
            {
                return;
            }

            IEnumerable<AdjustConfig> configs = AssetDatabase.FindAssets("t:" + nameof(AdjustConfig), new[] { "Assets" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<AdjustConfig>(AssetDatabase.GUIDToAssetPath(guid)));
            AdjustConfig asking = configs.FirstOrDefault(config => config != null && config.RequestTrackingPermission);
            string problem = asking == null
                ? null
                : FindProblem(asking.name, AdjustSettings.iOSUserTrackingUsageDescription,
                    AdjustSettings.iOSFrameworkAppTrackingTransparency);
            if (problem != null)
            {
                throw new BuildFailedException(problem);
            }
        }

        internal static string FindProblem(string configName, string usageDescription, bool hasFramework)
        {
            if (string.IsNullOrWhiteSpace(usageDescription))
            {
                return $"{configName} asks for the tracking permission, but {AdjustSdkSettingsBootstrap.SettingsPath} " +
                    "has no User Tracking Usage Description. Write why the app asks, or turn Request Tracking " +
                    "Permission off.";
            }

            return hasFramework
                ? null
                : $"{configName} asks for the tracking permission, but {AdjustSdkSettingsBootstrap.SettingsPath} " +
                    "leaves out the App Tracking Transparency framework. Turn it on.";
        }
    }
}
