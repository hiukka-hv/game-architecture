#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityArchitect.Systems.Analytics;

namespace UnityArchitect.Platforms.Unity.Analytics
{
    internal sealed class AnalyticsConsoleEventObserver :
        IAnalyticsEventObserver
    {
        private readonly SynchronizationContext _mainThreadContext;
        private readonly int _mainThreadId;

        public AnalyticsConsoleEventObserver()
        {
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

            string message = Format(analyticsEvent, result);
            bool warn = result.Status == AnalyticsTrackStatus.DroppedQueueFull;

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
            builder.Append("[UA][Analytics][")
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

        private static void Write(string message, bool warn)
        {
            if (warn)
            {
                Debug.LogWarning(message);
                return;
            }

            Debug.Log(message);
        }
    }
}
#endif
