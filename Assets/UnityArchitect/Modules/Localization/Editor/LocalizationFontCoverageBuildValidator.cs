using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    internal sealed class LocalizationFontCoverageBuildValidator :
        IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            string[] guids = AssetDatabase.FindAssets(
                "t:LocalizationFontCoverageProfile");
            Array.Sort(guids, StringComparer.Ordinal);
            List<string> failures = new List<string>();

            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index]);
                LocalizationFontCoverageProfile profile =
                    AssetDatabase.LoadAssetAtPath<
                        LocalizationFontCoverageProfile>(path);
                if (profile == null || !profile.ValidateOnBuild)
                {
                    continue;
                }

                try
                {
                    LocalizationFontCoverageReport coverage =
                        LocalizationFontCoverageUtility.Analyze(profile);
                    if (!coverage.FallbacksApplied)
                    {
                        failures.Add(
                            $"{path}: configured fallbacks are not applied " +
                            "to the primary TMP font.");
                    }
                    for (int localeIndex = 0;
                         localeIndex < coverage.Locales.Count;
                         localeIndex++)
                    {
                        LocalizationFontCoverageLocaleResult locale =
                            coverage.Locales[localeIndex];
                        if (!locale.IsReady)
                        {
                            failures.Add(
                                $"{path}: locale '{locale.Locale}' is missing " +
                                $"{locale.MissingCodePoints.Count} glyph(s): " +
                                LocalizationFontCoverageUtility
                                    .FormatCodePoints(
                                        locale.MissingCodePoints,
                                        8));
                        }
                    }
                }
                catch (Exception exception)
                {
                    failures.Add($"{path}: {exception.Message}");
                }
            }

            if (failures.Count > 0)
            {
                throw new BuildFailedException(
                    "Localization font coverage failed:\n- " +
                    string.Join("\n- ", failures));
            }
        }
    }
}
