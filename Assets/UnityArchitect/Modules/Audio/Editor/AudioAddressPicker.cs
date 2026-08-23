using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;

[assembly: InternalsVisibleTo(
    "UnityArchitect.Platforms.Unity.Audio.Tests")]

namespace UnityArchitect.Platforms.Unity.Audio.Editor
{
    internal sealed class AudioAddressPicker : PopupWindowContent
    {
        private readonly AudioEntryInfo[] _entries;
        private readonly string _currentAddress;
        private readonly Action<string> _onSelected;
        private readonly List<int> _visibleIndices = new List<int>();
        private string _search = string.Empty;
        private Vector2 _scroll;

        public AudioAddressPicker(
            AudioEntryInfo[] entries,
            string currentAddress,
            Action<string> onSelected)
        {
            _entries = entries == null
                ? Array.Empty<AudioEntryInfo>()
                : (AudioEntryInfo[])entries.Clone();
            _currentAddress = currentAddress ?? string.Empty;
            _onSelected = onSelected ??
                          throw new ArgumentNullException(nameof(onSelected));
            RebuildVisibleIndices();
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

            EditorGUILayout.Space(5f);
            EditorGUILayout.LabelField(
                "Audio Address",
                EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "Search by address, group, clip, or asset path.",
                EditorStyles.miniLabel);

            GUI.SetNextControlName("AudioAddressSearch");
            string nextSearch = EditorGUILayout.TextField(
                _search,
                EditorStyles.toolbarSearchField);
            if (!string.Equals(
                    nextSearch,
                    _search,
                    StringComparison.Ordinal))
            {
                _search = nextSearch;
                RebuildVisibleIndices();
            }

            if (currentEvent.type == EventType.Repaint &&
                string.IsNullOrEmpty(_search))
            {
                EditorGUI.FocusTextInControl("AudioAddressSearch");
            }

            EditorGUILayout.Space(3f);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            DrawOption(string.Empty, "None", string.Empty, string.Empty);

            for (int index = 0; index < _visibleIndices.Count; index++)
            {
                AudioEntryInfo entry = _entries[_visibleIndices[index]];
                DrawOption(
                    entry.Address,
                    entry.Address,
                    entry.GroupName,
                    entry.AssetPath);
            }

            if (_visibleIndices.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    string.IsNullOrWhiteSpace(_search)
                        ? "No Addressable AudioClip entries are available."
                        : "No audio address matches this search.",
                    MessageType.Info);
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

        private void RebuildVisibleIndices()
        {
            _visibleIndices.Clear();
            for (int index = 0; index < _entries.Length; index++)
            {
                if (MatchesSearch(_entries[index], _search))
                {
                    _visibleIndices.Add(index);
                }
            }
        }

        private void DrawOption(
            string value,
            string display,
            string groupName,
            string assetPath)
        {
            bool selected = string.Equals(
                value,
                _currentAddress,
                StringComparison.Ordinal);
            bool isNone = string.IsNullOrEmpty(value);
            float height = isNone ? 30f : 48f;
            Rect row = GUILayoutUtility.GetRect(
                0f,
                height,
                GUILayout.ExpandWidth(true));
            row.width = Mathf.Max(0f, row.width - 2f);

            if (Event.current.type == EventType.Repaint)
            {
                GUI.Box(row, GUIContent.none, EditorStyles.helpBox);
                if (selected)
                {
                    Color selection = EditorGUIUtility.isProSkin
                        ? new Color(0.20f, 0.48f, 0.78f, 0.45f)
                        : new Color(0.18f, 0.45f, 0.82f, 0.28f);
                    EditorGUI.DrawRect(
                        new Rect(
                            row.x + 1f,
                            row.y + 1f,
                            row.width - 2f,
                            row.height - 2f),
                        selection);
                    EditorGUI.DrawRect(
                        new Rect(
                            row.x + 1f,
                            row.y + 1f,
                            3f,
                            row.height - 2f),
                        new Color(0.20f, 0.58f, 0.95f, 1f));
                }

                Rect markerRect = new Rect(
                    row.x + 8f,
                    row.y + 5f,
                    18f,
                    EditorGUIUtility.singleLineHeight);
                GUI.Label(markerRect, selected ? "✓" : string.Empty);

                Rect addressRect = new Rect(
                    row.x + 28f,
                    row.y + (isNone ? 5f : 3f),
                    row.width - 34f,
                    EditorGUIUtility.singleLineHeight);
                GUI.Label(
                    addressRect,
                    new GUIContent(display, assetPath),
                    EditorStyles.label);

                if (!isNone)
                {
                    string details = string.IsNullOrEmpty(groupName)
                        ? assetPath
                        : $"{groupName} | {assetPath}";
                    Rect detailsRect = new Rect(
                        addressRect.x,
                        row.y + 23f,
                        addressRect.width,
                        EditorGUIUtility.singleLineHeight);
                    GUI.Label(
                        detailsRect,
                        new GUIContent(details, assetPath),
                        EditorStyles.miniLabel);
                }
            }

            EditorGUIUtility.AddCursorRect(row, MouseCursor.Link);
            if (GUI.Button(row, GUIContent.none, GUIStyle.none))
            {
                editorWindow.Close();
                _onSelected(value);
                GUIUtility.ExitGUI();
            }
        }

        private static bool Contains(string value, string search)
        {
            return (value?.IndexOf(
                        search,
                        StringComparison.OrdinalIgnoreCase) ?? -1) >= 0;
        }
    }
}
