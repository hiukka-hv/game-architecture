using System;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    /// <summary>
    /// Asset labels that steer the optimizer per asset: `OptimizeSkip` leaves the asset out of import policy and
    /// plans, `OptimizeProfile:&lt;id&gt;` picks a profile regardless of folder. Stateless; Editor main thread.
    /// </summary>
    internal static class OptimizationAssetLabels
    {
        public const string SkipLabel = "OptimizeSkip";
        public const string ProfilePrefix = "OptimizeProfile:";

        public static bool IsSkipped(string assetPath)
        {
            return Array.Exists(GetLabels(assetPath),
                label => string.Equals(label, SkipLabel, StringComparison.OrdinalIgnoreCase));
        }

        public static bool TryGetProfileId(string assetPath, out string profileId)
        {
            foreach (string label in GetLabels(assetPath))
            {
                if (label.StartsWith(ProfilePrefix, StringComparison.OrdinalIgnoreCase) &&
                    label.Length > ProfilePrefix.Length)
                {
                    profileId = label.Substring(ProfilePrefix.Length);
                    return true;
                }
            }

            profileId = string.Empty;
            return false;
        }

        private static string[] GetLabels(string assetPath)
        {
            GUID guid = string.IsNullOrEmpty(assetPath) ? default : AssetDatabase.GUIDFromAssetPath(assetPath);
            return guid.Empty() ? Array.Empty<string>() : AssetDatabase.GetLabels(guid);
        }
    }
}
