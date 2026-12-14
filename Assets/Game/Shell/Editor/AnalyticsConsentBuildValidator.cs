using UnityArchitect.Platforms.Unity.Advertising;
using UnityArchitect.Platforms.Unity.Analytics;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Warns when Analytics never asks for consent while Advertising shows a consent form.
    /// The ads form only covers ads, so an EU player who refuses it is still counted by
    /// Analytics. The build still finishes; a game released in the EU switches to AlwaysAsk.
    /// </summary>
    public sealed class AnalyticsConsentBuildValidator : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            string warning = FindWarning(FindAnalyticsModes(), HasAdvertisingConsent());
            if (!string.IsNullOrEmpty(warning))
            {
                Debug.LogError(warning);
            }
        }

        internal static string FindWarning(AnalyticsConsentMode[] analyticsModes, bool advertisingAsksConsent)
        {
            if (!advertisingAsksConsent)
            {
                return string.Empty;
            }

            foreach (AnalyticsConsentMode mode in analyticsModes)
            {
                if (mode == AnalyticsConsentMode.NeverAsk)
                {
                    return "Analytics consent mode is NeverAsk while Advertising shows a consent form. " +
                           "EU players who refuse the ads form are still counted by Analytics. " +
                           "Set AnalyticsConfig to AlwaysAsk before releasing in the EU.";
                }
            }

            return string.Empty;
        }

        private static AnalyticsConsentMode[] FindAnalyticsModes()
        {
            string[] guids = AssetDatabase.FindAssets("t:" + nameof(AnalyticsConfig));
            var modes = new AnalyticsConsentMode[guids.Length];
            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index]);
                modes[index] = AssetDatabase.LoadAssetAtPath<AnalyticsConfig>(path).ConsentMode;
            }

            return modes;
        }

        private static bool HasAdvertisingConsent()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(AdvertisingConfiguration)))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetDatabase.LoadAssetAtPath<AdvertisingConfiguration>(path).ConsentEnabled)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
