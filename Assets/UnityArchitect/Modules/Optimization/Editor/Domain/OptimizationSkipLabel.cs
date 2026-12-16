using System;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    /// <summary>
    /// Asset label that opts a single asset out of import policy and analysis plans, so hand-tuned
    /// importer settings survive Enforce Policy. Stateless; Editor main thread.
    /// </summary>
    internal static class OptimizationSkipLabel
    {
        public const string Label = "OptimizeSkip";

        public static bool IsSkipped(string assetPath)
        {
            GUID guid = AssetDatabase.GUIDFromAssetPath(assetPath);
            if (guid.Empty())
            {
                return false;
            }

            string[] labels = AssetDatabase.GetLabels(guid);
            return Array.Exists(labels, label => string.Equals(label, Label, StringComparison.OrdinalIgnoreCase));
        }
    }
}
