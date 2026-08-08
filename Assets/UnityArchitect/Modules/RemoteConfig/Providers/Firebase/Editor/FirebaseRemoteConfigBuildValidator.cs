using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace UnityArchitect.Platforms.Unity.RemoteConfig.Firebase.Editor
{
    internal sealed class FirebaseRemoteConfigBuildValidator :
        IPreprocessBuildWithReport
    {
        private const string AndroidConfig =
            "Assets/google-services.json";
        private const string IosConfig =
            "Assets/GoogleService-Info.plist";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (AssetDatabase.FindAssets(
                    "t:FirebaseRemoteConfigSourceAsset").Length == 0)
            {
                return;
            }

            switch (report.summary.platform)
            {
                case BuildTarget.Android:
                    RequireFile(AndroidConfig, "Firebase Android config");
                    break;
                case BuildTarget.iOS:
                    RequireFile(IosConfig, "Firebase iOS config");
                    break;
            }
        }

        private static void RequireFile(string path, string label)
        {
            if (!File.Exists(path))
            {
                throw new BuildFailedException(
                    $"{label} is missing at '{path}'. Download it from " +
                    "the Firebase Console for this application.");
            }
        }
    }
}
