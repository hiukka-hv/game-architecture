using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
#if UNITY_IOS
using UnityEditor.iOS.Xcode;
#endif

namespace UnityArchitect.Platforms.Unity.Privacy.Editor
{
    internal sealed class TrackingPermissionBuildStep : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        private const int AfterSdkUsageDescriptions = 1000;

        public int callbackOrder => AfterSdkUsageDescriptions;

        public void OnPreprocessBuild(BuildReport report)
        {
            string problem = report.summary.platform == BuildTarget.iOS ? FindProblem(FindAsking()) : null;
            if (problem != null)
            {
                throw new BuildFailedException(problem);
            }
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            PrivacyConfiguration asking = report.summary.platform == BuildTarget.iOS
                ? FindAsking().FirstOrDefault()
                : null;
            if (asking != null)
            {
                WriteUsageDescription(Path.Combine(report.summary.outputPath, "Info.plist"),
                    asking.TrackingUsageDescription.Trim());
            }
        }

        internal static string FindProblem(IReadOnlyList<PrivacyConfiguration> asking)
        {
            if (asking.Count > 1)
            {
                return "Several Privacy Configurations ask for the iOS tracking permission: " +
                    $"{string.Join(", ", asking.Select(config => config.name))}. Keep it on in one.";
            }

            return asking.Count == 1 && string.IsNullOrWhiteSpace(asking[0].TrackingUsageDescription)
                ? $"{asking[0].name} asks for the iOS tracking permission but has no Tracking Usage Description. " +
                  "Write why the app asks, or turn Ask Tracking Permission off."
                : null;
        }

        private static List<PrivacyConfiguration> FindAsking()
        {
            return AssetDatabase.FindAssets("t:" + nameof(PrivacyConfiguration), new[] { "Assets" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<PrivacyConfiguration>(
                    AssetDatabase.GUIDToAssetPath(guid)))
                .Where(config => config != null && config.AskTrackingPermission)
                .ToList();
        }

        private static void WriteUsageDescription(string plistPath, string description)
        {
#if UNITY_IOS
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            plist.root.SetString("NSUserTrackingUsageDescription", description);
            plist.WriteToFile(plistPath);
#endif
        }
    }
}
