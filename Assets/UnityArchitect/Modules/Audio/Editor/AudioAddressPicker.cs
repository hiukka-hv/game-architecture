using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

[assembly: InternalsVisibleTo(
    "UnityArchitect.Platforms.Unity.Audio.Tests")]

namespace UnityArchitect.Platforms.Unity.Audio.Editor
{
    internal sealed class AudioAddressPicker : PopupWindowContent
    {
        private const string SearchControlName = "AudioAddressSearch";
        private static readonly PickerRow NoneRow = new PickerRow(
            string.Empty,
            "None",
            string.Empty,
            "Clear the Audio Address.",
            null,
            0);

        private readonly PickerRow[] _rows;
        private readonly string _currentAddress;
        private readonly Func<string, bool> _onSelected;
        private readonly EditorUiList.SearchFilter<PickerRow> _filter =
            new EditorUiList.SearchFilter<PickerRow>(MatchesRowSearch);
        private readonly GUIContent _primaryContent = new GUIContent();
        private readonly GUIContent _secondaryContent = new GUIContent();
        private readonly GUIContent _badgeContent = new GUIContent();
        private string _error;
        private string _search = string.Empty;
        private Vector2 _scroll;
        private bool _didFocusSearch;

        public AudioAddressPicker(
            AudioEntryInfo[] entries,
            string currentAddress,
            Func<string, bool> onSelected)
        {
            AudioEntryInfo[] source = entries ??
                                      Array.Empty<AudioEntryInfo>();
            var matchCounts = new Dictionary<string, int>(
                StringComparer.Ordinal);
            for (int index = 0; index < source.Length; index++)
            {
                string address = source[index].Address;
                matchCounts.TryGetValue(address, out int count);
                matchCounts[address] = count + 1;
            }

            _rows = new PickerRow[source.Length];
            for (int index = 0; index < source.Length; index++)
            {
                AudioEntryInfo entry = source[index];
                string details = string.IsNullOrEmpty(entry.GroupName)
                    ? entry.AssetPath
                    : $"{entry.GroupName} · {entry.AssetPath}";
                string tooltip = string.IsNullOrEmpty(entry.GroupName)
                    ? entry.AssetPath
                    : $"{entry.Address}\nGroup: {entry.GroupName}\n" +
                      entry.AssetPath;
                _rows[index] = new PickerRow(
                    entry.Address,
                    entry.Address,
                    details,
                    tooltip,
                    entry,
                    matchCounts[entry.Address]);
            }
            _currentAddress = currentAddress ?? string.Empty;
            _onSelected = onSelected ??
                          throw new ArgumentNullException(nameof(onSelected));
        }

        public override Vector2 GetWindowSize()
        {
            return new Vector2(470f, 440f);
        }

        public override void OnGUI(Rect rect)
        {
            Event currentEvent = Event.current;
            if (currentEvent.type == EventType.KeyDown &&
                currentEvent.keyCode == KeyCode.Escape)
            {
                editorWindow.Close();
                currentEvent.Use();
                return;
            }

            if (!_didFocusSearch &&
                currentEvent.rawType == EventType.MouseDown)
            {
                _didFocusSearch = true;
            }

            EditorGUILayout.Space(5f);
            if (_error != null)
            {
                EditorGUILayout.HelpBox(_error, MessageType.Warning);
            }
            EditorGUILayout.LabelField(
                "Audio Address",
                EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "Search by address, group, clip, or asset path.",
                EditorStyles.miniLabel);

            GUI.SetNextControlName(SearchControlName);
            string nextSearch = EditorGUILayout.TextField(
                _search,
                EditorStyles.toolbarSearchField);
            if (!string.Equals(
                    nextSearch,
                    _search,
                    StringComparison.Ordinal))
            {
                _search = nextSearch;
                _filter.Invalidate();
            }

            if (!_didFocusSearch &&
                currentEvent.type == EventType.Repaint)
            {
                EditorGUI.FocusTextInControl(SearchControlName);
                _didFocusSearch = true;
                editorWindow?.Repaint();
            }

            EditorGUILayout.Space(3f);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            using (EditorUiProperty.AuthoringBusyScope())
            {
                DrawOption(NoneRow);

                IReadOnlyList<int> visibleIndices =
                    _filter.GetVisibleIndices(_rows, _search);

                for (int index = 0; index < visibleIndices.Count; index++)
                {
                    DrawOption(_rows[visibleIndices[index]]);
                }

                if (visibleIndices.Count == 0)
                {
                    EditorGUILayout.HelpBox(
                        string.IsNullOrWhiteSpace(_search)
                            ? "No Addressable AudioClip entries are " +
                              "available."
                            : "No audio address matches this search.",
                        MessageType.Info);
                }
            }

            EditorGUILayout.EndScrollView();
        }

        internal static bool MatchesSearch(
            AudioEntryInfo entry,
            string search)
        {
            if (entry == null)
            {
                return false;
            }

            string normalized = search?.Trim();
            if (string.IsNullOrEmpty(normalized))
            {
                return true;
            }

            return Contains(entry.Address, normalized) ||
                   Contains(entry.GroupName, normalized) ||
                   Contains(entry.AssetPath, normalized) ||
                   Contains(entry.Clip?.name, normalized);
        }

        private static bool MatchesRowSearch(
            PickerRow row,
            string search)
        {
            return row != null && MatchesSearch(row.Entry, search);
        }

        private void DrawOption(PickerRow row)
        {
            bool selected = string.Equals(
                row.Value,
                _currentAddress,
                StringComparison.Ordinal);
            EditorUiProperty.UpdateContent(
                _primaryContent,
                row.Primary,
                row.Tooltip);
            GUIContent secondary = string.IsNullOrEmpty(row.Secondary)
                ? null
                : EditorUiProperty.UpdateContent(
                    _secondaryContent,
                    row.Secondary,
                    row.Tooltip);
            GUIContent badge = row.MatchCount > 1
                ? EditorUiProperty.UpdateContent(
                    _badgeContent,
                    "Duplicate",
                    "This audio address has more than one owner.")
                : null;
            if (EditorUiList.SelectableRow(
                    _primaryContent,
                    secondary,
                    badge,
                    selected,
                    row.Entry == null ||
                    IsOptionSelectable(row.MatchCount)))
            {
                if (!_onSelected(row.Value))
                {
                    _error = "Audio address or target changed. Reopen the picker and select again.";
                    return;
                }
                editorWindow.Close();
                GUIUtility.ExitGUI();
            }
        }

        internal static bool IsOptionSelectable(int matchCount)
        {
            return matchCount == 1;
        }

        private static bool Contains(string value, string search)
        {
            return (value?.IndexOf(
                        search,
                        StringComparison.OrdinalIgnoreCase) ?? -1) >= 0;
        }

        private sealed class PickerRow
        {
            public string Value { get; }
            public string Primary { get; }
            public string Secondary { get; }
            public string Tooltip { get; }
            public AudioEntryInfo Entry { get; }
            public int MatchCount { get; }

            public PickerRow(
                string value,
                string primary,
                string secondary,
                string tooltip,
                AudioEntryInfo entry,
                int matchCount)
            {
                Value = value ?? string.Empty;
                Primary = primary ?? string.Empty;
                Secondary = secondary ?? string.Empty;
                Tooltip = tooltip ?? string.Empty;
                Entry = entry;
                MatchCount = matchCount;
            }
        }
    }
}
