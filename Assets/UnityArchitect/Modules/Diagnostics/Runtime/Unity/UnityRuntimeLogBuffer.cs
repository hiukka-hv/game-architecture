using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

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
        private readonly Queue<string> _entries = new Queue<string>();
        private readonly object _gate = new object();

        private void Awake()
        {
            Application.logMessageReceivedThreaded += Receive;
        }

        private void OnDestroy()
        {
            Application.logMessageReceivedThreaded -= Receive;
        }

        public string[] Read()
        {
            lock (_gate)
            {
                return _entries.ToArray();
            }
        }

        public void Clear()
        {
            lock (_gate)
            {
                _entries.Clear();
            }
        }

        private void Receive(string message, string stackTrace, LogType type)
        {
            string body = Limit(message, MaximumTextLength);
            string stack = Limit(stackTrace, Math.Max(0, MaximumTextLength - body.Length));
            string text = $"{DateTimeOffset.UtcNow:HH:mm:ss.fff} UTC [{type}] " +
                Redact(body + "\n" + stack);

            lock (_gate)
            {
                if (_entries.Count == Capacity)
                {
                    _entries.Dequeue();
                }
                _entries.Enqueue(text);
            }
        }

        private static string Limit(string text, int limit)
        {
            return string.IsNullOrEmpty(text) ? string.Empty :
                text.Length <= limit ? text : text.Substring(0, limit) + "…";
        }

        private static string Redact(string text)
        {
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
