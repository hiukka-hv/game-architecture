using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityArchitect.Core.Diagnostics;

namespace UnityArchitect.Platforms.Unity.Diagnostics
{
    public sealed class UnityRuntimeLogBuffer : MonoBehaviour
    {
        private const int Capacity = 200;
        private const int MaximumTextLength = 4096;
        private static readonly string[] SensitiveMarkers =
        {
            "authorization", "bearer ", "api_key", "apikey", "api key", "password",
            "access_token", "refresh_token", "receipt", "secret"
        };
        private readonly Queue<UnityRuntimeLogEntry> _entries = new Queue<UnityRuntimeLogEntry>();
        private readonly object _gate = new object();
        private long _errorCount;
        private bool _stopped;

        public long ErrorCount { get { lock (_gate) { return _errorCount; } } }

        public UnityRuntimeLogEntry[] ReadEntries()
        {
            lock (_gate)
            {
                return _entries.ToArray();
            }
        }

        private void Awake()
        {
            Application.logMessageReceivedThreaded += Receive;
        }

        private void OnDestroy()
        {
            StopCapture();
        }

        public void StopCapture()
        {
            lock (_gate)
            {
                _stopped = true;
            }
            Application.logMessageReceivedThreaded -= Receive;
        }

        public string[] Read()
        {
            lock (_gate)
            {
                string[] result = new string[_entries.Count];
                int index = 0;
                foreach (UnityRuntimeLogEntry entry in _entries)
                {
                    result[index++] = entry.Text;
                }
                return result;
            }
        }

        public void Clear()
        {
            lock (_gate)
            {
                _entries.Clear();
                _errorCount = 0;
            }
        }

        private void Receive(string message, string stackTrace, LogType type)
        {
            string body = Limit(message, MaximumTextLength);
            string stack = Limit(stackTrace, Math.Max(0, MaximumTextLength - body.Length));
            UnityRuntimeLogEntry entry = new UnityRuntimeLogEntry(
                DateTimeOffset.UtcNow, type, Redact(body).TrimEnd(), Redact(stack).TrimEnd());

            lock (_gate)
            {
                if (_stopped)
                {
                    return;
                }
                if (_entries.Count == Capacity)
                {
                    _entries.Dequeue();
                }
                _entries.Enqueue(entry);
                if (entry.Severity == DebugSeverity.Error && _errorCount < long.MaxValue)
                {
                    _errorCount++;
                }
            }
        }

        // Most messages carry no marker: checking the whole text first avoids splitting and rebuilding it.
        private static bool ContainsSensitiveMarker(string text)
        {
            foreach (string marker in SensitiveMarkers)
            {
                if (text.IndexOf(marker, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static string Limit(string text, int limit)
        {
            return string.IsNullOrEmpty(text) ? string.Empty :
                text.Length <= limit ? text : text.Substring(0, limit) + "…";
        }

        internal static string Redact(string text)
        {
            if (!ContainsSensitiveMarker(text))
            {
                return text;
            }

            StringBuilder result = new StringBuilder(text.Length);
            foreach (string line in text.Split('\n'))
            {
                bool sensitive = false;
                foreach (string marker in SensitiveMarkers)
                {
                    if (line.IndexOf(marker, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        sensitive = true;
                        break;
                    }
                }
                result.AppendLine(sensitive ? "[Sensitive log line redacted]" : line);
            }
            return result.ToString();
        }
    }
}
