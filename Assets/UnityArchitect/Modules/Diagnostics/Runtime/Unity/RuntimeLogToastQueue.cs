using System;
using System.Collections.Generic;
using UnityArchitect.Core.Diagnostics;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Diagnostics
{
    /// <summary>
    /// Decides which Unity log messages show as on-screen toasts: filters by level, shortens and redacts the text,
    /// drops a repeat of a visible message, and keeps a bounded number visible and waiting. Add may be called from any
    /// thread; Tick and Visible belong to the main thread. Independent of the game's in-app notifications.
    /// </summary>
    public sealed class RuntimeLogToastQueue
    {
        public const int MaximumVisible = 3;
        public const int MaximumWaiting = 5;
        public const int MaximumLength = 160;

        private readonly object _gate = new object();
        private readonly Queue<RuntimeLogToast> _waiting = new Queue<RuntimeLogToast>();
        private readonly List<RuntimeLogToast> _visible = new List<RuntimeLogToast>();
        private readonly DebugSeverity _minimumLevel;
        private readonly float _durationSeconds;

        public RuntimeLogToastQueue(DebugSeverity minimumLevel, float durationSeconds)
        {
            if (durationSeconds <= 0f || float.IsNaN(durationSeconds) || float.IsInfinity(durationSeconds))
            {
                throw new ArgumentOutOfRangeException(nameof(durationSeconds));
            }

            _minimumLevel = minimumLevel;
            _durationSeconds = durationSeconds;
        }

        public IReadOnlyList<RuntimeLogToast> Visible => _visible;

        /// <returns>True when the message was accepted for display.</returns>
        public bool Add(LogType type, string message)
        {
            DebugSeverity severity = ToSeverity(type);
            if (severity < _minimumLevel)
            {
                return false;
            }

            string text = Shorten(message);
            if (text.Length == 0)
            {
                return false;
            }

            lock (_gate)
            {
                if (Contains(text))
                {
                    return false;
                }

                if (_waiting.Count >= MaximumWaiting)
                {
                    _waiting.Dequeue();
                }

                _waiting.Enqueue(new RuntimeLogToast(severity, text));
                return true;
            }
        }

        /// <returns>True when the visible list changed.</returns>
        public bool Tick(float now)
        {
            lock (_gate)
            {
                bool changed = _visible.RemoveAll(toast => now >= toast.HideAt) > 0;
                while (_visible.Count < MaximumVisible && _waiting.Count > 0)
                {
                    RuntimeLogToast toast = _waiting.Dequeue();
                    toast.HideAt = now + _durationSeconds;
                    _visible.Add(toast);
                    changed = true;
                }

                return changed;
            }
        }

        internal static DebugSeverity ToSeverity(LogType type)
        {
            return type == LogType.Log ? DebugSeverity.Info :
                type == LogType.Warning ? DebugSeverity.Warning : DebugSeverity.Error;
        }

        internal static string Shorten(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return string.Empty;
            }

            string firstLine = UnityRuntimeLogBuffer.Redact(message.Trim()).Split('\n')[0].TrimEnd();
            return firstLine.Length <= MaximumLength ? firstLine : firstLine.Substring(0, MaximumLength) + "…";
        }

        private bool Contains(string text)
        {
            foreach (RuntimeLogToast toast in _waiting)
            {
                if (toast.Text == text)
                {
                    return true;
                }
            }

            foreach (RuntimeLogToast toast in _visible)
            {
                if (toast.Text == text)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>One log message shown on screen until <see cref="HideAt"/> (unscaled seconds).</summary>
    public sealed class RuntimeLogToast
    {
        internal RuntimeLogToast(DebugSeverity severity, string text)
        {
            Severity = severity;
            Text = text;
        }

        public DebugSeverity Severity { get; }
        public string Text { get; }
        public float HideAt { get; internal set; }
    }
}
