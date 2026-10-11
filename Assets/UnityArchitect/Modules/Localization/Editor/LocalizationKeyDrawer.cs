using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    [CustomPropertyDrawer(typeof(LocalizationKeyAttribute))]
    internal sealed class LocalizationKeyDrawer : PropertyDrawer
    {
        private static readonly GUIContent SchemaErrorContent = new GUIContent(
            "LocalizationKey requires a string field.");
        private readonly GUIContent _selectorContent = new GUIContent();
        private string _cachedMissingValue;
        private string _cachedMissingTooltip;

        public override void OnGUI(
            Rect position,
            SerializedProperty property,
            GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.String)
            {
                EditorGUI.BeginProperty(position, label, property);
                EditorGUI.HelpBox(
                    EditorGUI.IndentedRect(position),
                    SchemaErrorContent.text,
                    MessageType.Error);
                EditorGUI.EndProperty();
                return;
            }

            EditorGUI.BeginProperty(position, label, property);
            using (var contentScope =
                   new EditorUiProperty.ContentScope(position))
            {
            bool configReady =
                LocalizationConfigEditorUtility.TryGetActiveConfig(
                    out LocalizationConfig config);
            LocalizationKeyCatalogSnapshot snapshot = null;
            bool catalogReady = configReady && config != null &&
                LocalizationKeyCatalogCache.TryGet(config, out snapshot);
            bool catalogError = catalogReady &&
                                !string.IsNullOrEmpty(snapshot.Error);
            bool mixed = property.hasMultipleDifferentValues;
            string current = mixed
                ? string.Empty
                : property.stringValue ?? string.Empty;
            bool missing = catalogReady && !catalogError && current.Length > 0 &&
                           !snapshot.FallbackValues.ContainsKey(current);
            EditorUiProperty.SelectorState state = mixed
                ? EditorUiProperty.SelectorState.Mixed
                : catalogError
                    ? EditorUiProperty.SelectorState.Error
                : !configReady || config != null && !catalogReady
                    ? EditorUiProperty.SelectorState.Loading
                    : config == null && current.Length > 0
                        ? EditorUiProperty.SelectorState.Error
                    : current.Length == 0
                        ? EditorUiProperty.SelectorState.Empty
                        : missing
                            ? EditorUiProperty.SelectorState.Missing
                            : EditorUiProperty.SelectorState.Normal;
            string tooltip = catalogError
                ? snapshot.Error
                : missing
                ? GetMissingTooltip(current)
                : catalogReady && current.Length > 0
                    ? snapshot.FallbackValues[current]
                    : config == null
                        ? "Open Localization Manager and choose an active config."
                        : catalogReady
                            ? snapshot.SourcePath
                            : "Localization catalog is loading.";
            EditorUiProperty.UpdateSelectorContent(
                _selectorContent,
                current,
                catalogError
                    ? "Catalog error"
                    : configReady && config == null
                        ? "Choose config…"
                        : "None",
                state,
                tooltip);
            EditorUiProperty.Layout layout =
                EditorUiProperty.CalculateLayout(
                    contentScope.Position,
                    EditorGUIUtility.singleLineHeight,
                    EditorUiProperty.GetLabelWidth(label),
                    false,
                    0f);
            if (layout.Label.width > 0f)
            {
                EditorGUI.LabelField(layout.Label, label);
            }

            bool busy = EditorApplication.isCompiling ||
                        EditorApplication.isUpdating;
            using (EditorUiProperty.AuthoringBusyScope(busy))
            {
                bool enabled = configReady &&
                               (config == null || catalogReady && !catalogError);
                if (EditorUiProperty.DrawSelector(
                        layout.Control,
                        _selectorContent,
                        state,
                        enabled))
                {
                    if (config == null)
                    {
                        LocalizationManagerWindow.Open();
                    }
                    else
                    {
                        UnityEngine.Object[] targets =
                            property.serializedObject.targetObjects;
                        string propertyPath = property.propertyPath;
                        property.serializedObject.ApplyModifiedProperties();
                        EditorUiSelectionSnapshot targetsSnapshot = new EditorUiSelectionSnapshot(targets);
                        EditorUiSelectionSnapshot configSnapshot = new EditorUiSelectionSnapshot(config);
                        PopupWindow.Show(
                            layout.Control,
                            new LocalizationKeyPicker(
                                config,
                                snapshot,
                                current,
                                selected =>
                                    ApplySelection(targets, propertyPath, selected, config,
                                        targetsSnapshot, configSnapshot)));
                    }
                }
            }
            }

            EditorGUI.EndProperty();
        }

        internal static bool ApplySelection(
            UnityEngine.Object[] targets, string path, string key, LocalizationConfig config,
            EditorUiSelectionSnapshot targetSnapshot, EditorUiSelectionSnapshot configSnapshot)
        {
            if (!targetSnapshot.IsCurrent() || !configSnapshot.IsCurrent() ||
                LocalizationConfigEditorUtility.GetActiveConfig() != config)
            {
                return false;
            }

            try
            {
                config.Validate();
                if (!string.IsNullOrEmpty(key) && !LocalizationConfigEditorUtility.GetKeys(config).Contains(key))
                {
                    return false;
                }
            }
            catch (Exception)
            {
                return false;
            }

            EditorUiProperty.ApplyStringToTargets(targets, path, key, "Select Localization Key");
            return true;
        }

        public override float GetPropertyHeight(
            SerializedProperty property,
            GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.String)
            {
                return EditorUiProperty.GetHelpBoxHeight(
                    SchemaErrorContent,
                    EditorUiProperty.GetCurrentContentWidth());
            }

            return EditorUiProperty.GetHeight(
                EditorUiProperty.GetCurrentContentWidth(),
                EditorGUIUtility.singleLineHeight,
                EditorUiProperty.GetLabelWidth(label),
                false,
                0f);
        }

        private string GetMissingTooltip(string value)
        {
            if (string.Equals(
                    _cachedMissingValue,
                    value,
                    StringComparison.Ordinal))
            {
                return _cachedMissingTooltip;
            }

            _cachedMissingValue = value;
            _cachedMissingTooltip =
                $"Localization key '{value}' is not in the active config.";
            return _cachedMissingTooltip;
        }
    }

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
            EditorGUILayout.Space(EditorUiMetrics.InnerSpacing);
            EditorUiLayout.DrawSectionHeader(
                "Localization Key",
                _sourcePath);
            using (EditorUiProperty.AuthoringBusyScope())
            {
                _search = EditorGUILayout.TextField(
                    _search,
                    EditorStyles.toolbarSearchField);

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
                    EditorUiProperty.UpdateContent(
                        _primaryContent,
                        key,
                        fallback);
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
                    EditorGUILayout.HelpBox(
                        "No localization key matches this search.",
                        MessageType.Info);
                }
                EditorGUILayout.EndScrollView();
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
            EditorApplication.isPlayingOrWillChangePlaymode ||
            EditorApplication.isCompiling ||
            EditorApplication.isUpdating;
    }

    internal sealed class LocalizationKeyCatalogSnapshot
    {
        public IReadOnlyList<string> Keys;
        public IReadOnlyDictionary<string, string> FallbackValues;
        public string Error;
        public string SourcePath;
    }

    internal static class LocalizationKeyCatalogCache
    {
        private static readonly Dictionary<int, LocalizationKeyCatalogSnapshot>
            Snapshots =
                new Dictionary<int, LocalizationKeyCatalogSnapshot>();
        private static readonly Dictionary<int, int> PendingGenerations =
            new Dictionary<int, int>();
        private static int _generation;

        static LocalizationKeyCatalogCache()
        {
            EditorApplication.projectChanged += InvalidateAll;
            Undo.undoRedoPerformed += InvalidateAll;
            Undo.postprocessModifications += OnPostprocessModifications;
        }

        public static bool TryGet(
            LocalizationConfig config,
            out LocalizationKeyCatalogSnapshot snapshot)
        {
            if (config == null)
            {
                snapshot = null;
                return false;
            }

            int instanceId = config.GetInstanceID();
            if (Snapshots.TryGetValue(instanceId, out snapshot))
            {
                return true;
            }

            ScheduleBuild(config, instanceId, _generation);
            return false;
        }

        public static void Invalidate(LocalizationConfig config)
        {
            if (config == null)
            {
                return;
            }

            _generation++;
            int instanceId = config.GetInstanceID();
            Snapshots.Remove(instanceId);
            PendingGenerations.Remove(instanceId);
            InternalEditorUtility.RepaintAllViews();
        }

        private static void ScheduleBuild(
            LocalizationConfig config,
            int instanceId,
            int generation)
        {
            if (PendingGenerations.TryGetValue(
                    instanceId,
                    out int pendingGeneration) &&
                pendingGeneration == generation)
            {
                return;
            }

            PendingGenerations[instanceId] = generation;

            EditorApplication.delayCall += () =>
            {
                if (!PendingGenerations.TryGetValue(
                        instanceId,
                        out int currentGeneration) ||
                    currentGeneration != generation)
                {
                    return;
                }

                PendingGenerations.Remove(instanceId);
                if (config == null || generation != _generation)
                {
                    return;
                }

                Snapshots[instanceId] = BuildSnapshot(config);
                InternalEditorUtility.RepaintAllViews();
            };
        }

        private static LocalizationKeyCatalogSnapshot BuildSnapshot(
            LocalizationConfig config)
        {
            try
            {
                LocalizationEditorDocument document =
                    LocalizationConfigEditorUtility.ReadDocument(config);
                LocalizationEditorLocale fallback =
                    document.FindLocale(document.FallbackLocale);
                List<string> keys = document.GetAllKeys();
                var fallbackValues = new Dictionary<string, string>(
                    keys.Count,
                    StringComparer.Ordinal);
                for (int index = 0; index < keys.Count; index++)
                {
                    string key = keys[index];
                    fallbackValues[key] =
                        fallback?.FindEntry(key)?.Value ?? string.Empty;
                }

                return new LocalizationKeyCatalogSnapshot
                {
                    Keys = keys.AsReadOnly(),
                    FallbackValues = fallbackValues,
                    Error = string.Empty,
                    SourcePath = AssetDatabase.GetAssetPath(config)
                };
            }
            catch (Exception exception)
            {
                return new LocalizationKeyCatalogSnapshot
                {
                    Keys = Array.Empty<string>(),
                    FallbackValues =
                        new Dictionary<string, string>(StringComparer.Ordinal),
                    Error = exception.Message,
                    SourcePath = AssetDatabase.GetAssetPath(config)
                };
            }
        }

        private static UndoPropertyModification[] OnPostprocessModifications(
            UndoPropertyModification[] modifications)
        {
            if (modifications == null)
            {
                return modifications;
            }

            for (int index = 0; index < modifications.Length; index++)
            {
                if (modifications[index].currentValue?.target is
                    LocalizationConfig config)
                {
                    Invalidate(config);
                }
            }

            return modifications;
        }

        private static void InvalidateAll()
        {
            _generation++;
            Snapshots.Clear();
            PendingGenerations.Clear();
            InternalEditorUtility.RepaintAllViews();
        }
    }
}
