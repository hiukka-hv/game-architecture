using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.IAP.Editor
{
    public sealed partial class IAPProductIdPropertyDrawer : PropertyDrawer
    {
        private sealed class IAPProductPicker : PopupWindowContent
        {
            private static readonly GUIContent NoneContent = new GUIContent("None", "Clear the IAP Product ID.");

            private IAPCatalogEditorUtility.ProductOption[] _options;
            private readonly IAPProductIdPropertyDrawer _owner;
            private readonly EditorUiSelectionSnapshot _targetsSnapshot;
            private EditorUiSelectionSnapshot _contextSnapshot;
            private IAPConfiguration _configuration;
            private string _status;
            private readonly string _currentId;
            private readonly UnityEngine.Object[] _targets;
            private readonly string _propertyPath;
            private readonly EditorUiList.SearchFilter<
                IAPCatalogEditorUtility.ProductOption> _filter =
                    new EditorUiList.SearchFilter<
                        IAPCatalogEditorUtility.ProductOption>(MatchesSearch);
            private readonly GUIContent _primaryContent = new GUIContent();
            private readonly GUIContent _secondaryContent = new GUIContent();
            private readonly GUIContent _badgeContent = new GUIContent();
            private string _search = string.Empty;
            private Vector2 _scroll;
            private bool _didFocusSearch;

            public IAPProductPicker(
                IAPCatalogEditorUtility.ProductOption[] options,
                string currentId,
                UnityEngine.Object[] targets,
                string propertyPath,
                IAPProductIdPropertyDrawer owner)
            {
                _options = options ??
                    Array.Empty<IAPCatalogEditorUtility.ProductOption>();
                _currentId = currentId ?? string.Empty;
                _targets = targets ?? Array.Empty<UnityEngine.Object>();
                _propertyPath = propertyPath ?? string.Empty;
                _owner = owner;
                _targetsSnapshot = new EditorUiSelectionSnapshot(_targets);
                SetConfiguration(owner._configuration);
            }

            private void SetConfiguration(IAPConfiguration configuration)
            {
                _configuration = configuration;
                _owner._configuration = configuration;
                _contextSnapshot = configuration != null && configuration.Catalog != null
                    ? new EditorUiSelectionSnapshot(configuration, configuration.Catalog) : null;
                IAPCatalogEditorUtility.Invalidate();
                _options = _contextSnapshot == null ? Array.Empty<IAPCatalogEditorUtility.ProductOption>() :
                    IAPCatalogEditorUtility.GetCatalogOptions(configuration.Catalog);
                _filter.Invalidate();
                _status = null;
            }

            public override Vector2 GetWindowSize()
            {
                return new Vector2(480f, 440f);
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
                EditorGUILayout.LabelField("IAP Product", EditorStyles.boldLabel);
                EditorGUILayout.LabelField("Search by stable ID, title, type, or catalog.", EditorStyles.miniLabel);

                using (EditorUiProperty.AuthoringBusyScope())
                {
                    IAPConfiguration selected = (IAPConfiguration)EditorGUILayout.ObjectField(
                        "Configuration", _configuration, typeof(IAPConfiguration), false);
                    if (selected != _configuration)
                    {
                        SetConfiguration(selected);
                    }
                }

                if (_contextSnapshot == null)
                {
                    EditorGUILayout.HelpBox("Select a Configuration with a catalog. " +
                        "This only sets the picker context.", MessageType.Info);
                }
                if (!string.IsNullOrEmpty(_status))
                {
                    EditorGUILayout.HelpBox(_status, MessageType.Warning);
                }

                GUI.SetNextControlName("IAPProductSearch");
                string nextSearch = EditorGUILayout.TextField(_search, EditorStyles.toolbarSearchField);
                if (!string.Equals(nextSearch, _search, StringComparison.Ordinal))
                {
                    _search = nextSearch;
                    _filter.Invalidate();
                }

                if (!_didFocusSearch &&
                    currentEvent.type == EventType.Repaint)
                {
                    EditorGUI.FocusTextInControl("IAPProductSearch");
                    _didFocusSearch = true;
                    editorWindow?.Repaint();
                }

                EditorGUILayout.Space(3f);
                _scroll = EditorGUILayout.BeginScrollView(_scroll);
                using (EditorUiProperty.AuthoringBusyScope())
                {
                    DrawNoneOption();
                    IReadOnlyList<int> visibleIndices =
                        _filter.GetVisibleIndices(_options, _search);
                    for (int index = 0;
                         index < visibleIndices.Count;
                         index++)
                    {
                        DrawOption(_options[visibleIndices[index]]);
                    }

                    if (visibleIndices.Count == 0)
                    {
                        EditorGUILayout.HelpBox(
                            string.IsNullOrWhiteSpace(_search)
                                ? "No valid IAP products are available."
                                : "No product matches this search.",
                            MessageType.Info);
                    }
                }

                EditorGUILayout.EndScrollView();
            }

            private void DrawNoneOption()
            {
                bool selected = string.IsNullOrEmpty(_currentId);
                if (EditorUiList.SelectableRow(NoneContent, null, null, selected))
                {
                    Select(string.Empty);
                }
            }

            private void DrawOption(IAPCatalogEditorUtility.ProductOption option)
            {
                EditorUiProperty.UpdateContent(_primaryContent, option.Id, option.Tooltip);
                EditorUiProperty.UpdateContent(_secondaryContent, option.Detail, option.Tooltip);
                GUIContent badge = null;
                if (option.MatchCount > 1)
                {
                    badge = EditorUiProperty.UpdateContent(
                        _badgeContent,
                        "Duplicate",
                        "This stable product ID has more than one owner.");
                }

                bool selected = string.Equals(option.Id, _currentId, StringComparison.Ordinal);
                if (EditorUiList.SelectableRow(
                        _primaryContent,
                        _secondaryContent,
                        badge,
                        selected,
                        IsOptionSelectable(option.MatchCount)))
                {
                    Select(option.Id);
                }
            }

            private void Select(string productId)
            {
                if (!ApplySelection(_targets, _propertyPath, productId, _configuration,
                        _targetsSnapshot, _contextSnapshot))
                {
                    _status = "Selection changed or is no longer valid. Close and reopen this picker.";
                    return;
                }
                editorWindow.Close();
                GUIUtility.ExitGUI();
            }

            private static bool MatchesSearch(IAPCatalogEditorUtility.ProductOption option, string search)
            {
                return Contains(option.Id, search) ||
                       Contains(option.Label, search) ||
                       Contains(option.Detail, search);
            }

            private static bool Contains(string value, string search)
            {
                return (value?.IndexOf(
                            search,
                            StringComparison.OrdinalIgnoreCase) ?? -1) >= 0;
            }
        }
    }
}
