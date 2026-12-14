using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    internal sealed class LocalizationKeyPicker : PopupWindowContent
    {
        private readonly string _current;
        private readonly Func<string, bool> _onSelected;
        private readonly IReadOnlyList<string> _keys;
        private readonly IReadOnlyDictionary<string, string> _fallbackValues;
        private readonly string _sourcePath;
        private readonly EditorUiList.SearchFilter<string> _filter;
        private readonly GUIContent _primaryContent = new GUIContent();
        private readonly GUIContent _secondaryContent = new GUIContent();
        private string _search = string.Empty;
        private string _error;
        private Vector2 _scroll;

        public LocalizationKeyPicker(
            LocalizationConfig config,
            LocalizationKeyCatalogSnapshot snapshot,
            string current,
            Func<string, bool> onSelected)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            _current = current ?? string.Empty;
            _onSelected = onSelected ??
                          throw new ArgumentNullException(nameof(onSelected));
            _keys = snapshot.Keys;
            _fallbackValues = snapshot.FallbackValues;
            _sourcePath = snapshot.SourcePath;
            _filter = new EditorUiList.SearchFilter<string>(Matches);
        }

        public override Vector2 GetWindowSize()
        {
            return new Vector2(410f, 430f);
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

            if (!string.IsNullOrEmpty(_error))
            {
                EditorGUILayout.HelpBox(_error, MessageType.Warning);
            }

            using (EditorUiPage.Card("Localization Key"))
            {
                EditorGUILayout.LabelField(_sourcePath, EditorUiStyles.Subtitle);
                using (EditorUiProperty.AuthoringBusyScope())
                {
                    _search = EditorGUILayout.TextField(_search, EditorStyles.toolbarSearchField);

                    _scroll = EditorGUILayout.BeginScrollView(_scroll);
                    if (EditorUiList.SelectableRow(
                            EditorGUIUtility.TrTextContent("None"),
                            null,
                            null,
                            _current.Length == 0))
                    {
                        Select(string.Empty);
                    }

                    IReadOnlyList<int> visible =
                        _filter.GetVisibleIndices(_keys, _search);
                    for (int index = 0; index < visible.Count; index++)
                    {
                        string key = _keys[visible[index]];
                        string fallback = _fallbackValues[key];
                        EditorUiProperty.UpdateContent(_primaryContent, key, fallback);
                        EditorUiProperty.UpdateContent(
                            _secondaryContent,
                            string.IsNullOrEmpty(fallback)
                                ? "No fallback text"
                                : fallback,
                            fallback);
                        if (EditorUiList.SelectableRow(
                                _primaryContent,
                                _secondaryContent,
                                null,
                                string.Equals(
                                    key,
                                    _current,
                                    StringComparison.Ordinal)))
                        {
                            Select(key);
                        }
                    }

                    if (visible.Count == 0 && !string.IsNullOrWhiteSpace(_search))
                    {
                        EditorUiPage.Hint("No localization key matches this search.");
                    }
                    EditorGUILayout.EndScrollView();
                }
            }
        }

        private bool Matches(string key, string query)
        {
            return key.IndexOf(
                       query,
                       StringComparison.OrdinalIgnoreCase) >= 0 ||
                   (_fallbackValues.TryGetValue(key, out string fallback) &&
                    fallback.IndexOf(
                        query,
                        StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private void Select(string selected)
        {
            if (IsAuthoringBusy())
            {
                return;
            }

            if (!_onSelected(selected))
            {
                _error = "Config, key or target changed. Reopen the picker.";
                return;
            }
            editorWindow.Close();
            GUIUtility.ExitGUI();
        }

        private static bool IsAuthoringBusy() =>
            EditorUiProperty.IsAuthoringBusy();
    }
}
