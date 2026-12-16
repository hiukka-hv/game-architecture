using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.Logging;

namespace UnityArchitect.Platforms.Unity.Analytics
{
    /// <summary>
    /// Writes one entry per tracking result and per user property change, in the order the game made them: through
    /// the game's log service under the Analytics source when one is registered, otherwise to the Unity Console.
    /// Created by <see cref="UnityAnalyticsModule"/> on the main thread; entries from other threads are posted back to it.
    /// </summary>
    internal sealed class AnalyticsConsoleEventObserver :
        IAnalyticsEventObserver,
        IAnalyticsUserPropertyObserver
    {
        internal const string LogSource = "Analytics";
        private const string ConsolePrefix = "[UA][" + LogSource + "]";

        private readonly ILogService _logging;
        private readonly SynchronizationContext _mainThreadContext;
        private readonly int _mainThreadId;

        public AnalyticsConsoleEventObserver(ILogService logging = null)
        {
            _logging = logging?.ForSource(LogSource);
            _mainThreadContext = SynchronizationContext.Current;
            _mainThreadId = Thread.CurrentThread.ManagedThreadId;
        }

        public void Observe(
            AnalyticsEvent analyticsEvent,
            AnalyticsTrackResult result)
        {
            if (analyticsEvent == null)
            {
                return;
            }

            Post(Format(analyticsEvent, result), result.Status == AnalyticsTrackStatus.DroppedQueueFull);
        }

        public void Observe(AnalyticsUserProperty property)
        {
            string value = property.HasValue ? FormatValue(property.Value) : "cleared";
            Post("[UserProperty] " + property.Name + " = " + value, false);
        }

        private void Post(string message, bool warn)
        {
            if (_mainThreadContext != null &&
                Thread.CurrentThread.ManagedThreadId != _mainThreadId)
            {
                _mainThreadContext.Post(
                    _ => Write(message, warn),
                    null);
                return;
            }

            Write(message, warn);
        }

        private static string Format(
            AnalyticsEvent analyticsEvent,
            AnalyticsTrackResult result)
        {
            var builder = new StringBuilder(192);
            builder.Append('[')
                .Append(result.Status)
                .Append("] ")
                .Append(analyticsEvent.Name);

            if (analyticsEvent.Properties.Count > 0)
            {
                var keys = new List<string>(
                    analyticsEvent.Properties.Keys);
                keys.Sort(StringComparer.Ordinal);

                for (int index = 0; index < keys.Count; index++)
                {
                    string key = keys[index];
                    builder.Append('\n')
                        .Append("  ")
                        .Append(key)
                        .Append(" = ")
                        .Append(FormatValue(
                            analyticsEvent.Properties[key]));
                }
            }

            builder.Append('\n')
                .Append("  pending_events = ")
                .Append(result.PendingEventCount);
            return builder.ToString();
        }

        private static string FormatValue(AnalyticsValue value)
        {
            switch (value.Type)
            {
                case AnalyticsValueType.String:
                    value.TryGetString(out string text);
                    return "string(\"" + Escape(text) + "\")";
                case AnalyticsValueType.Boolean:
                    value.TryGetBoolean(out bool boolean);
                    return "bool(" +
                           boolean.ToString().ToLowerInvariant() +
                           ")";
                case AnalyticsValueType.Integer:
                    value.TryGetInteger(out long integer);
                    return "integer(" +
                           integer.ToString(CultureInfo.InvariantCulture) +
                           ")";
                case AnalyticsValueType.Number:
                    value.TryGetNumber(out double number);
                    return "number(" +
                           number.ToString(CultureInfo.InvariantCulture) +
                           ")";
                default:
                    return "unknown";
            }
        }

        private static string Escape(string value)
        {
            return (value ?? string.Empty)
                .Replace("\\", "\\\\")
                .Replace("\r", "\\r")
                .Replace("\n", "\\n")
                .Replace("\"", "\\\"");
        }

        private void Write(string message, bool warn)
        {
            if (_logging != null)
            {
                _logging.Log(warn ? LogLevel.Warning : LogLevel.Information, message);
                return;
            }

            if (warn)
            {
                Debug.LogWarning(ConsolePrefix + message);
                return;
            }

            Debug.Log(ConsolePrefix + message);
        }
    }
}
