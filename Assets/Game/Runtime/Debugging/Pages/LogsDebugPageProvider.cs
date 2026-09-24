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
        private string[] _entries = Array.Empty<string>();
        private readonly List<string> _labels = new List<string>();
        private int _selected = -1;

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
                .Value("Capture", () => "Latest 200 entries; Refresh takes a stable snapshot")
                .TextField("Filter / source / severity", () => _filter, value => _filter = value)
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
                .Control(new DebugChoice("Entries", () => _labels, () => _selected, index => _selected = index))
                .Control(new DebugTextArea("Message and stack trace", Selected))
                .Button("Copy filtered snapshot", token =>
                {
                    GUIUtility.systemCopyBuffer = string.Join("\n\n", _entries);
                    return Task.CompletedTask;
                })
                .Value("Privacy", () =>
                    "Common credential lines are redacted, not all personal data. Review before sharing.")
                .Build();
        }

        private string Selected() => _selected >= 0 && _selected < _entries.Length
            ? _entries[_selected] : "No matching logs. Capture starts when Diagnostics is enabled.";

        private void Refresh()
        {
            List<string> entries = new List<string>();
            _labels.Clear();
            string[] source = _buffer.Read();
            for (int index = source.Length - 1; index >= 0; index--)
            {
                string value = source[index];
                if (value.IndexOf(_filter.Trim(), StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }
                entries.Add(value);
                int end = value.IndexOf('\n');
                string label = end < 0 ? value : value.Substring(0, end);
                _labels.Add(label.Length > 100 ? label.Substring(0, 100) + "…" : label);
            }
            _entries = entries.ToArray();
            _selected = _entries.Length > 0 ? 0 : -1;
        }
    }
}
