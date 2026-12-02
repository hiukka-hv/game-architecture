using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Audio.Editor;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Scene.Editor;
using UnityArchitect.Platforms.Unity.Save.Editor;

namespace Game.Editor
{
    public sealed partial class ArchitectureDashboardWindow
    {
        private void DrawStartupTiming()
        {
            DrawSection("Editor Startup Timing");
            EditorGUILayout.HelpBox(
                "Captures existing SceneTiming and SplashTiming logs during Editor Play Mode. " +
                "Only recognized successful operation logs are included; missing logs are not zero-duration measurements. " +
                "Operation durations may overlap and must not be summed as total startup time. " +
                "The latest Editor Play session retains up to 150 samples.",
                MessageType.None);

            ArchitectureStartupTimingReport report = ArchitectureStartupTimingMonitor.GetReport();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (EditorUiLayout.CompactButton("Copy Report", 104f,
                        "Copy the captured startup measurements."))
                {
                    EditorGUIUtility.systemCopyBuffer = ArchitectureStartupTimingMonitor.BuildReport();
                    ShowNotification(new GUIContent("Startup timing report copied"));
                }
                if (EditorUiLayout.CompactButton("Clear Timing", 104f,
                        "Remove the latest Editor timing samples."))
                {
                    ArchitectureStartupTimingMonitor.Clear();
                    report = ArchitectureStartupTimingMonitor.GetReport();
                }
            }

            if (report.samples.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "No recognized successful timing samples have been captured. " +
                    "Run the application in Play Mode with timing logging enabled.",
                    MessageType.Info);
                return;
            }

            DrawMetric("Started (UTC)", report.startedAtUtc);
            DrawMetric("Build Target", report.buildTarget);
            DrawMetric("Captured Operations", report.samples.Count.ToString());
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            DrawTimingSummary(report);
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            DrawTimingSamples(report);
        }

        private static void DrawTimingSummary(ArchitectureStartupTimingReport report)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>();
            Dictionary<string, int> slowest = new Dictionary<string, int>();
            foreach (ArchitectureStartupTimingSample sample in report.samples)
            {
                counts.TryGetValue(sample.category, out int count);
                counts[sample.category] = count + 1;
                slowest.TryGetValue(sample.category, out int maximum);
                slowest[sample.category] = Math.Max(maximum, sample.milliseconds);
            }

            DrawSection("Timing Summary");
            List<string> categories = new List<string>(counts.Keys);
            categories.Sort(StringComparer.Ordinal);
            foreach (string category in categories)
            {
                DrawMetric(category, $"{counts[category]} operation(s); slowest {slowest[category]} ms");
            }
        }

        private static void DrawTimingSamples(ArchitectureStartupTimingReport report)
        {
            DrawSection("Captured Operations");
            for (int index = report.samples.Count - 1; index >= 0; index--)
            {
                ArchitectureStartupTimingSample sample = report.samples[index];
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(
                        sample.category + " · " + sample.name,
                        EditorStyles.boldLabel);
                    DrawMetric("Duration", sample.milliseconds + " ms");
                    if (sample.category == "Scene Root")
                    {
                        DrawMetric("Service Providers", sample.providerMilliseconds + " ms");
                    }
                }
            }
        }

        private void ExportManifest()
        {
            ArchitectureManifest manifest =
                ArchitectureManifestExporter.Export();

            ShowNotification(
                new GUIContent(
                    "Manifest exported · " +
                    manifest.ProjectFingerprint.Substring(0, 8)));
        }
    }
}
