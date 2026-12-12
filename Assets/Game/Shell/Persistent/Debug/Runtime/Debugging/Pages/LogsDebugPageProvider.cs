using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Platforms.Unity.Diagnostics;

namespace Game.Debugging
{
    internal sealed class LogsDebugPageProvider : IDebugPageProvider, IDebugPageGroupProvider
    {
        private readonly UnityRuntimeLogBuffer _buffer;
        private string _filter = string.Empty;
        private UnityRuntimeLogEntry[] _entries = Array.Empty<UnityRuntimeLogEntry>();
        private readonly List<string> _labels = new List<string>();
        private int _selected = -1;
        private DebugSeverity? _severity;
        private bool _showStack;

        public void ShowErrors()
        {
            _severity = DebugSeverity.Error;
            _filter = string.Empty;
            Refresh();
        }

        public LogsDebugPageProvider(UnityRuntimeLogBuffer buffer)
        {
            _buffer = buffer;
        }

        public string Id => "logs";
        public string DisplayName => "Runtime logs";
        public int Order => 0;
        public DebugPageGroup Group => DebugPageGroup.Logs;

        public DebugPage CreatePage()
        {
            Refresh();
            return new DebugPageBuilder(Id, DisplayName)
                .OnOpen(token => { Refresh(); return Task.CompletedTask; })
                .Value("Capture", () => $"Latest 200 retained · {_buffer.ErrorCount} errors since Clear")
                .Value("Filter", () => $"{_severity?.ToString() ?? "All"} · {_entries.Length} matching entries")
                .Control(new DebugActionRow("Severity",
                    new DebugButton("All", token => SetSeverity(null)),
                    new DebugButton("Info", token => SetSeverity(DebugSeverity.Info)),
                    new DebugButton("Warn", token => SetSeverity(DebugSeverity.Warning)),
                    new DebugButton("Error", token => SetSeverity(DebugSeverity.Error))))
                .TextField("Search logs", () => _filter, value => { _filter = value; Refresh(); })
                .Control(new DebugActionRow("Logs",
                    new DebugButton("Refresh", token => { Refresh(); return Task.CompletedTask; }),
                    new DebugButton("Copy", token =>
                    {
                        GUIUtility.systemCopyBuffer = Selected();
                        return Task.CompletedTask;
                    }),
                    new DebugButton("Clear", token =>
                    {
                        _buffer.Clear();
                        Refresh();
                        return Task.CompletedTask;
                    })))
                .Control(new DebugChoice("Entries", () => _labels, () => _selected,
                    index => { _selected = index; _showStack = false; },
                    severity: index => _entries[index].Severity))
                .Value("Selected", () => Entry == null ? "No matching logs. Try All or clear search." :
                    $"{Entry.Type} · {Entry.Time:HH:mm:ss.fff} UTC")
                .Control(new DebugTextArea("Message", () => Entry?.Message ?? "No entry selected."))
                .Button("Show / hide stack trace", token =>
                {
                    _showStack = !_showStack;
                    return Task.CompletedTask;
                })
                .When(() => Entry != null && !string.IsNullOrEmpty(Entry.StackTrace))
                .Control(new DebugTextArea("Stack trace", () => Entry?.StackTrace ?? string.Empty))
                .When(() => _showStack)
                .Button("Copy filtered snapshot", token =>
                {
                    GUIUtility.systemCopyBuffer = string.Join("\n\n", Array.ConvertAll(_entries, entry => entry.Text));
                    return Task.CompletedTask;
                })
                .Value("Privacy", () =>
                    "Common credential lines are redacted, not all personal data. Review before sharing.")
                .Build();
        }

        private UnityRuntimeLogEntry Entry => _selected >= 0 && _selected < _entries.Length
            ? _entries[_selected] : null;

        private string Selected() => Entry?.Text ?? "No matching logs.";

        private Task SetSeverity(DebugSeverity? severity)
        {
            _severity = severity;
            Refresh();
            return Task.CompletedTask;
        }

        private void Refresh()
        {
            List<UnityRuntimeLogEntry> entries = new List<UnityRuntimeLogEntry>();
            _labels.Clear();
            UnityRuntimeLogEntry[] source = _buffer.ReadEntries();
            for (int index = source.Length - 1; index >= 0; index--)
            {
                UnityRuntimeLogEntry entry = source[index];
                if ((_severity.HasValue && entry.Severity != _severity.Value) ||
                    entry.Text.IndexOf(_filter.Trim(), StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }
                entries.Add(entry);
                int end = entry.Message.IndexOf('\n');
                string message = end < 0 ? entry.Message : entry.Message.Substring(0, end);
                string label = $"[{entry.Severity}] {entry.Time:HH:mm:ss}\n{message}";
                _labels.Add(label.Length > 100 ? label.Substring(0, 100) + "…" : label);
            }
            _entries = entries.ToArray();
            _selected = _entries.Length > 0 ? 0 : -1;
            _showStack = false;
        }
    }
}
