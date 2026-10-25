using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    [Serializable]
    internal sealed class ArchitectureStartupTimingSample
    {
        public string category;
        public string name;
        public int milliseconds;
        public int providerMilliseconds;
    }

    [Serializable]
    internal sealed class ArchitectureStartupTimingReport
    {
        public string startedAtUtc;
        public string buildTarget;
        public List<ArchitectureStartupTimingSample> samples = new List<ArchitectureStartupTimingSample>();
    }

    [InitializeOnLoad]
    internal static class ArchitectureStartupTimingMonitor
    {
        private const string SessionKey = "Game.Architecture.StartupTiming.Latest";

        static ArchitectureStartupTimingMonitor()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            Application.logMessageReceived += OnLogMessageReceived;
        }

        internal static ArchitectureStartupTimingReport GetReport()
        {
            string json = SessionState.GetString(SessionKey, string.Empty);
            if (string.IsNullOrEmpty(json))
            {
                return new ArchitectureStartupTimingReport();
            }

            try
            {
                ArchitectureStartupTimingReport report =
                    JsonUtility.FromJson<ArchitectureStartupTimingReport>(json);
                if (report == null)
                {
                    return new ArchitectureStartupTimingReport();
                }
                if (report.samples == null)
                {
                    report.samples = new List<ArchitectureStartupTimingSample>();
                }
                return report;
            }
            catch (ArgumentException)
            {
                return new ArchitectureStartupTimingReport();
            }
        }

        internal static void Clear()
        {
            SessionState.SetString(SessionKey, string.Empty);
        }

        internal static string BuildReport()
        {
            ArchitectureStartupTimingReport report = GetReport();
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Unity Architect Startup Timing (Editor Play Mode)");
            builder.AppendLine("Run: " + report.startedAtUtc);
            builder.AppendLine("Build target: " + report.buildTarget);
            builder.AppendLine("Category,Name,Milliseconds,ProviderMilliseconds");
            foreach (ArchitectureStartupTimingSample sample in report.samples)
            {
                builder.Append(sample.category).Append(',');
                builder.Append(sample.name).Append(',');
                builder.Append(sample.milliseconds.ToString(CultureInfo.InvariantCulture)).Append(',');
                builder.AppendLine(sample.providerMilliseconds.ToString(CultureInfo.InvariantCulture));
            }
            return builder.ToString();
        }

        internal static bool TryParse(string message, out ArchitectureStartupTimingSample sample)
        {
            sample = null;
            if (string.IsNullOrEmpty(message) || !message.Contains("completed=True"))
            {
                return false;
            }

            string category;
            string name;
            string metric;
            if (message.StartsWith("[SceneTiming] addressableScene ", StringComparison.Ordinal))
            {
                category = "Scene Load";
                name = FindValue(message, "id");
                metric = "loadMs";
            }
            else if (message.StartsWith("[SceneTiming] sceneRoot ", StringComparison.Ordinal))
            {
                category = "Scene Root";
                name = FindValue(message, "name");
                metric = "totalMs";
            }
            else if (message.StartsWith("[SceneTiming] sceneOperation ", StringComparison.Ordinal))
            {
                category = "Scene Operation";
                name = FindValue(message, "id") + "/" + FindValue(message, "action");
                metric = "totalMs";
            }
            else if (message.StartsWith("[SplashTiming] ", StringComparison.Ordinal))
            {
                category = "Splash";
                name = FindValue(message, "route");
                metric = "elapsedMs";
            }
            else
            {
                return false;
            }

            string raw = FindValue(message, metric);
            if (string.IsNullOrEmpty(name) ||
                !int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out int elapsed))
            {
                return false;
            }

            int.TryParse(FindValue(message, "providerMs"), NumberStyles.None,
                CultureInfo.InvariantCulture, out int provider);
            sample = new ArchitectureStartupTimingSample
            {
                category = category,
                name = name,
                milliseconds = elapsed,
                providerMilliseconds = provider
            };
            return true;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.ExitingEditMode)
            {
                return;
            }

            ArchitectureStartupTimingReport report = new ArchitectureStartupTimingReport
            {
                startedAtUtc = DateTime.UtcNow.ToString("O"),
                buildTarget = EditorUserBuildSettings.activeBuildTarget.ToString()
            };
            SessionState.SetString(SessionKey, JsonUtility.ToJson(report));
        }

        private static void OnLogMessageReceived(string message, string stackTrace, LogType logType)
        {
            if (logType != LogType.Log || !EditorApplication.isPlayingOrWillChangePlaymode ||
                !TryParse(message, out ArchitectureStartupTimingSample sample))
            {
                return;
            }

            ArchitectureStartupTimingReport report = GetReport();
            if (report.samples.Count >= 150)
            {
                report.samples.RemoveAt(0);
            }
            report.samples.Add(sample);
            SessionState.SetString(SessionKey, JsonUtility.ToJson(report));
        }

        private static string FindValue(string message, string key)
        {
            string search = " " + key + "=";
            int begin = message.IndexOf(search, StringComparison.Ordinal);
            if (begin < 0)
            {
                return string.Empty;
            }

            begin += search.Length;
            int end = message.IndexOf(' ', begin);
            return end < 0 ? message.Substring(begin) : message.Substring(begin, end - begin);
        }
    }
}
