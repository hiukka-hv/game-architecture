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
            return BuildReport(GetReport());
        }

        internal static string BuildReport(ArchitectureStartupTimingReport report)
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Unity Architect Startup Timing (Editor Play Mode)");
            builder.AppendLine("Run: " + report.startedAtUtc);
            builder.AppendLine("Build target: " + report.buildTarget);
            builder.AppendLine("Category,Name,Milliseconds,ProviderMilliseconds");
            foreach (ArchitectureStartupTimingSample sample in report.samples)
            {
                builder.Append(EscapeCsv(sample.category)).Append(',');
                builder.Append(EscapeCsv(sample.name)).Append(',');
                builder.Append(sample.milliseconds.ToString(CultureInfo.InvariantCulture)).Append(',');
                builder.AppendLine(sample.providerMilliseconds.ToString(CultureInfo.InvariantCulture));
            }
            return builder.ToString();
        }

        internal static string EscapeCsv(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            return value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0
                ? "\"" + value.Replace("\"", "\"\"") + "\""
                : value;
        }

        internal static bool TryParse(string message, out ArchitectureStartupTimingSample sample)
        {
            sample = null;
            if (string.IsNullOrEmpty(message) ||
                !string.Equals(FindValue(message, "completed"), "True", StringComparison.Ordinal))
            {
                return false;
            }

            if (!TryClassify(message, out string category, out string name, out string metric))
            {
                return false;
            }

            string raw = FindValue(message, metric);
            if (string.IsNullOrEmpty(name) ||
                !int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out int elapsed))
            {
                return false;
            }

            string rawProvider = FindValue(message, "providerMs");
            int provider = 0;
            if (rawProvider.Length != 0 &&
                !int.TryParse(rawProvider, NumberStyles.None, CultureInfo.InvariantCulture, out provider))
            {
                return false;
            }
            sample = new ArchitectureStartupTimingSample
            {
                category = category,
                name = name,
                milliseconds = elapsed,
                providerMilliseconds = provider
            };
            return true;
        }

        /// <summary>Identifies a known timing log line and returns its category, sample name and metric key.</summary>
        private static bool TryClassify(string message, out string category, out string name, out string metric)
        {
            category = null;
            name = null;
            metric = null;
            if (message.StartsWith("[SceneTiming] addressableScene ", StringComparison.Ordinal))
            {
                category = "Scene Load";
                name = FindValue(message, "id");
                metric = "loadMs";
                return true;
            }

            if (message.StartsWith("[SceneTiming] sceneRoot ", StringComparison.Ordinal))
            {
                category = "Scene Root";
                name = FindValue(message, "name");
                metric = "totalMs";
                return true;
            }

            if (message.StartsWith("[SceneTiming] sceneOperation ", StringComparison.Ordinal))
            {
                string id = FindValue(message, "id");
                string action = FindValue(message, "action");
                if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(action))
                {
                    return false;
                }

                category = "Scene Operation";
                name = id + "/" + action;
                metric = "totalMs";
                return true;
            }

            if (message.StartsWith("[SplashTiming] ", StringComparison.Ordinal))
            {
                category = "Splash";
                name = FindValue(message, "route");
                metric = "elapsedMs";
                return true;
            }

            return false;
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
