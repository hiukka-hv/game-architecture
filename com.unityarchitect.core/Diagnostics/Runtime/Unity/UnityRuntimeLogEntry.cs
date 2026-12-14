using System;
using UnityEngine;
using UnityArchitect.Core.Diagnostics;

namespace UnityArchitect.Platforms.Unity.Diagnostics
{
    /// <summary>
    /// One captured Unity log message, already redacted and size-limited.
    /// </summary>
    public sealed class UnityRuntimeLogEntry
    {
        public DateTimeOffset Time { get; }
        public LogType Type { get; }
        public DebugSeverity Severity { get; }
        public string Message { get; }
        public string StackTrace { get; }
        public string Text { get; }

        public UnityRuntimeLogEntry(DateTimeOffset time, LogType type, string message, string stackTrace)
        {
            Time = time;
            Type = type;
            Severity = type == LogType.Warning ? DebugSeverity.Warning :
                type == LogType.Log ? DebugSeverity.Info : DebugSeverity.Error;
            Message = message ?? string.Empty;
            StackTrace = stackTrace ?? string.Empty;
            Text = $"{time:HH:mm:ss.fff} UTC [{type}] {Message}\n{StackTrace}";
        }
    }
}
