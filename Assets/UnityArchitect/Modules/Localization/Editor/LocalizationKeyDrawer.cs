using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    [CustomPropertyDrawer(typeof(LocalizationKeyAttribute))]
    internal sealed class LocalizationKeyDrawer : PropertyDrawer
    {
        public override void OnGUI(
            Rect position,
            SerializedProperty property,
            GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.String)
            {
                EditorGUI.HelpBox(
                    position,
                    "LocalizationKey requires a string field.",
                    MessageType.Error);
                return;
            }

            EditorGUI.BeginProperty(position, label, property);
            Rect valueRect = EditorGUI.PrefixLabel(position, label);
            LocalizationConfig config =
                LocalizationConfigEditorUtility.GetActiveConfig();
            if (config == null)
            {
                if (GUI.Button(
                        valueRect,
                        "Choose Localization Config...",
                        EditorStyles.popup))
                {
                    LocalizationManagerWindow.Open();
                }

                EditorGUI.EndProperty();
                return;
            }

            string current = property.hasMultipleDifferentValues
                ? "—"
                : property.stringValue;
            LocalizationKeyCatalogSnapshot snapshot =
                LocalizationKeyCatalogCache.Get(config);
            bool valid = string.IsNullOrEmpty(current) ||
                         snapshot.FallbackValues.ContainsKey(current);
            string display = property.hasMultipleDifferentValues
                ? current
                : string.IsNullOrEmpty(current)
                    ? "None"
                    : valid
                        ? current
                        : $"Missing: {current}";
            string tooltip = valid && !string.IsNullOrEmpty(current)
                ? snapshot.FallbackValues[current]
                : AssetDatabase.GetAssetPath(config);

            Color previousColor = GUI.color;
            if (!valid)
            {
                GUI.color = new Color(1f, 0.65f, 0.65f, 1f);
            }

            if (GUI.Button(
                    valueRect,
                    new GUIContent(display, tooltip),
                    EditorStyles.popup))
            {
                UnityEngine.Object[] targets =
                    property.serializedObject.targetObjects;
                string propertyPath = property.propertyPath;
                PopupWindow.Show(
                    valueRect,
                    new LocalizationKeyPicker(
                        config,
                        current,
                        selected => ApplySelection(
                            targets,
                            propertyPath,
                            selected)));
            }

            GUI.color = previousColor;
            EditorGUI.EndProperty();
        }

        private static void ApplySelection(
            UnityEngine.Object[] targets,
            string propertyPath,
            string selected)
        {
            Undo.RecordObjects(targets, "Select Localization Key");
            for (int index = 0; index < targets.Length; index++)
            {
                UnityEngine.Object target = targets[index];
                if (target == null)
                {
                    continue;
                }

                SerializedObject serialized = new SerializedObject(target);
                SerializedProperty property =
                    serialized.FindProperty(propertyPath);
                if (property == null ||
                    property.propertyType != SerializedPropertyType.String)
                {
                    continue;
                }

                property.stringValue = selected ?? string.Empty;
                serialized.ApplyModifiedProperties();
                EditorUtility.SetDirty(target);
            }
        }
    }

    internal sealed class LocalizationKeyPicker : PopupWindowContent
    {
        private readonly LocalizationConfig _config;
        private readonly string _current;
        private readonly Action<string> _onSelected;
        private readonly List<string> _keys;
        private readonly Dictionary<string, string> _fallbackValues;
        private string _search = string.Empty;
        private Vector2 _scroll;

        public LocalizationKeyPicker(
            LocalizationConfig config,
            string current,
            Action<string> onSelected)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _current = current ?? string.Empty;
            _onSelected = onSelected ??
                          throw new ArgumentNullException(nameof(onSelected));
            LocalizationKeyCatalogSnapshot snapshot =
                LocalizationKeyCatalogCache.Get(config);
            _keys = snapshot.Keys;
            _fallbackValues = snapshot.FallbackValues;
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

            EditorGUILayout.Space(5f);
            EditorGUILayout.LabelField(
                "Localization Key",
                EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                AssetDatabase.GetAssetPath(_config),
                EditorStyles.miniLabel);

            GUI.SetNextControlName("LocalizationKeySearch");
            _search = EditorGUILayout.TextField(
                _search,
                EditorStyles.toolbarSearchField);
            if (currentEvent.type == EventType.Repaint &&
                string.IsNullOrEmpty(_search))
            {
                EditorGUI.FocusTextInControl("LocalizationKeySearch");
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            DrawOption(string.Empty, "None", string.Empty);

            int visibleCount = 0;
            for (int index = 0; index < _keys.Count; index++)
            {
                string key = _keys[index];
                string fallback = _fallbackValues[key];
                if (!Matches(key, fallback, _search))
                {
                    continue;
                }

                visibleCount++;
                DrawOption(key, key, fallback);
            }

            if (visibleCount == 0 && !string.IsNullOrWhiteSpace(_search))
            {
                EditorGUILayout.HelpBox(
                    "No localization key matches this search.",
                    MessageType.Info);
            }
            EditorGUILayout.EndScrollView();
        }

        private void DrawOption(
            string value,
            string display,
            string fallback)
        {
            bool selected = string.Equals(
                value,
                _current,
                StringComparison.Ordinal);
            float height = string.IsNullOrEmpty(value) ? 30f : 44f;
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

                Rect marker = new Rect(
                    row.x + 8f,
                    row.y + 5f,
                    18f,
                    EditorGUIUtility.singleLineHeight);
                GUI.Label(marker, selected ? "✓" : string.Empty);

                Rect keyRect = new Rect(
                    row.x + 28f,
                    row.y + (string.IsNullOrEmpty(value) ? 5f : 3f),
                    row.width - 34f,
                    EditorGUIUtility.singleLineHeight);
                GUI.Label(
                    keyRect,
                    new GUIContent(display, fallback),
                    EditorStyles.label);

                if (!string.IsNullOrEmpty(value))
                {
                    Rect previewRect = new Rect(
                        keyRect.x,
                        row.y + 21f,
                        keyRect.width,
                        EditorGUIUtility.singleLineHeight);
                    GUI.Label(
                        previewRect,
                        new GUIContent(
                            string.IsNullOrEmpty(fallback)
                                ? "No fallback text"
                                : fallback,
                            fallback),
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

        private static bool Matches(
            string key,
            string fallback,
            string search)
        {
            string normalized = search?.Trim();
            if (string.IsNullOrEmpty(normalized))
            {
                return true;
            }

            return key.IndexOf(
                       normalized,
                       StringComparison.OrdinalIgnoreCase) >= 0 ||
                   (fallback?.IndexOf(
                        normalized,
                        StringComparison.OrdinalIgnoreCase) ?? -1) >= 0;
        }
    }

    internal sealed class LocalizationKeyCatalogSnapshot
    {
        public List<string> Keys;
        public Dictionary<string, string> FallbackValues;
    }

    internal static class LocalizationKeyCatalogCache
    {
        private static readonly Dictionary<int, LocalizationKeyCatalogSnapshot>
            Snapshots =
                new Dictionary<int, LocalizationKeyCatalogSnapshot>();

        static LocalizationKeyCatalogCache()
        {
            EditorApplication.projectChanged += InvalidateAll;
        }

        public static LocalizationKeyCatalogSnapshot Get(
            LocalizationConfig config)
        {
            int instanceId = config.GetInstanceID();
            if (Snapshots.TryGetValue(
                    instanceId,
                    out LocalizationKeyCatalogSnapshot cached))
            {
                return cached;
            }

            LocalizationEditorDocument document =
                LocalizationConfigEditorUtility.ReadDocument(config);
            LocalizationEditorLocale fallback =
                document.FindLocale(document.FallbackLocale);
            List<string> keys = document.GetAllKeys();
            Dictionary<string, string> fallbackValues =
                new Dictionary<string, string>(StringComparer.Ordinal);
            for (int index = 0; index < keys.Count; index++)
            {
                string key = keys[index];
                fallbackValues[key] =
                    fallback?.FindEntry(key)?.Value ?? string.Empty;
            }

            LocalizationKeyCatalogSnapshot snapshot =
                new LocalizationKeyCatalogSnapshot
                {
                    Keys = keys,
                    FallbackValues = fallbackValues
                };
            Snapshots[instanceId] = snapshot;
            return snapshot;
        }

        public static void Invalidate(LocalizationConfig config)
        {
            if (config != null)
            {
                Snapshots.Remove(config.GetInstanceID());
            }
        }

        private static void InvalidateAll()
        {
            Snapshots.Clear();
        }
    }
}
