using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.Editor
{
    [CustomEditor(typeof(AdvertisingCatalog))]
    public sealed class AdvertisingCatalogEditor : UnityEditor.Editor
    {
        private SerializedProperty _entries;

        private void OnEnable()
        {
            _entries = serializedObject.FindProperty("entries");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.HelpBox(
                "Gameplay uses stable placement IDs. Provider-specific ad " +
                "unit IDs stay in this catalog and are selected by the " +
                "installed provider adapter.",
                MessageType.Info);

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                EditorGUILayout.PropertyField(
                    _entries,
                    new GUIContent("Placements"),
                    true);
            }

            serializedObject.ApplyModifiedProperties();
            EditorGUILayout.Space(8f);

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(
                           EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    if (GUILayout.Button(
                            "Add Placement",
                            GUILayout.Height(30f)))
                    {
                        PopupWindow.Show(
                            GUILayoutUtility.GetLastRect(),
                            new AdvertisingPlacementCreatePopup(
                                (AdvertisingCatalog)target));
                    }
                }

                if (GUILayout.Button(
                        "Validate Catalog",
                        GUILayout.Height(30f)))
                {
                    ValidateCatalog();
                }
            }
        }

        private void ValidateCatalog()
        {
            AdvertisingCatalogEditorUtility.Invalidate();
            List<string> errors =
                AdvertisingCatalogEditorUtility.ValidateCatalog(
                    (AdvertisingCatalog)target);

            EditorUtility.DisplayDialog(
                "Advertising Catalog Validation",
                errors.Count == 0
                    ? "Placement IDs and platform ad unit mappings are valid."
                    : string.Join("\n\n", errors),
                "OK");
        }
    }

    internal sealed class AdvertisingPlacementCreatePopup :
        PopupWindowContent
    {
        private const float Width = 440f;
        private const float Height = 390f;

        private readonly AdvertisingCatalog _catalog;
        private string _placementId = string.Empty;
        private AdvertisingFormat _format = AdvertisingFormat.Interstitial;
        private bool _sameAdUnitId;
        private string _androidAdUnitId = string.Empty;
        private string _appleAdUnitId = string.Empty;
        private bool _enabled = true;
        private bool _autoPreload = true;
        private bool _suppressWhenAdFree = true;
        private float _minimumIntervalSeconds;
        private int _maxShowsPerSession;
        private string _error = string.Empty;

        public AdvertisingPlacementCreatePopup(AdvertisingCatalog catalog)
        {
            _catalog = catalog
                ? catalog
                : throw new ArgumentNullException(nameof(catalog));
        }

        public override Vector2 GetWindowSize()
        {
            return new Vector2(Width, Height);
        }

        public override void OnGUI(Rect rect)
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField(
                "Add Advertising Placement",
                EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Use a stable app placement ID. Ad unit IDs belong to the " +
                "provider dashboards and may differ per platform.",
                MessageType.Info);

            _placementId = EditorGUILayout.TextField(
                new GUIContent("Placement ID"),
                _placementId);
            EditorGUI.BeginChangeCheck();
            AdvertisingFormat nextFormat =
                (AdvertisingFormat)EditorGUILayout.EnumPopup(
                    new GUIContent("Format"),
                    _format);

            if (EditorGUI.EndChangeCheck())
            {
                _format = nextFormat;
                _suppressWhenAdFree =
                    _format != AdvertisingFormat.Rewarded;
            }
            _sameAdUnitId = EditorGUILayout.Toggle(
                new GUIContent("Same Ad Unit ID"),
                _sameAdUnitId);

            if (_sameAdUnitId)
            {
                _androidAdUnitId = EditorGUILayout.TextField(
                    new GUIContent("Ad Unit ID"),
                    _androidAdUnitId);
            }
            else
            {
                _androidAdUnitId = EditorGUILayout.TextField(
                    new GUIContent("Android Ad Unit ID"),
                    _androidAdUnitId);
                _appleAdUnitId = EditorGUILayout.TextField(
                    new GUIContent("Apple Ad Unit ID"),
                    _appleAdUnitId);
            }

            EditorGUILayout.Space(4f);
            _enabled = EditorGUILayout.Toggle("Enabled", _enabled);
            _autoPreload = EditorGUILayout.Toggle(
                "Auto Preload",
                _autoPreload);
            _suppressWhenAdFree = EditorGUILayout.Toggle(
                "Suppress When Ad Free",
                _suppressWhenAdFree);
            _minimumIntervalSeconds = EditorGUILayout.FloatField(
                "Minimum Interval (s)",
                _minimumIntervalSeconds);
            _maxShowsPerSession = EditorGUILayout.IntField(
                "Max Shows Per Session",
                _maxShowsPerSession);

            if (!string.IsNullOrWhiteSpace(_error))
            {
                EditorGUILayout.HelpBox(_error, MessageType.Error);
            }

            GUILayout.FlexibleSpace();

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Cancel", GUILayout.Height(28f)))
                {
                    editorWindow.Close();
                }

                using (new EditorGUI.DisabledScope(
                           EditorApplication.isPlayingOrWillChangePlaymode ||
                           string.IsNullOrWhiteSpace(_placementId)))
                {
                    if (GUILayout.Button(
                            "Add Placement",
                            GUILayout.Height(28f)))
                    {
                        TryAddPlacement();
                    }
                }
            }
        }

        private void TryAddPlacement()
        {
            try
            {
                string appleId = _sameAdUnitId
                    ? _androidAdUnitId
                    : _appleAdUnitId;
                var definition = new AdvertisingPlacementDefinition(
                    _placementId,
                    _format,
                    _androidAdUnitId,
                    appleId,
                    _enabled,
                    _autoPreload,
                    _suppressWhenAdFree,
                    TimeSpan.FromSeconds(_minimumIntervalSeconds),
                    _maxShowsPerSession);
                string conflict =
                    AdvertisingCatalogEditorUtility.FindPlacementConflict(
                        definition.Id,
                        definition.AndroidAdUnitId,
                        definition.AppleAdUnitId);

                if (!string.IsNullOrEmpty(conflict))
                {
                    _error = conflict;
                    return;
                }

                AddToCatalog(definition);
                _error = string.Empty;
                editorWindow.Close();
            }
            catch (Exception exception)
            {
                _error = exception.Message;
            }
        }

        private void AddToCatalog(
            AdvertisingPlacementDefinition definition)
        {
            Undo.RecordObject(_catalog, "Add Advertising Placement");
            var serializedCatalog = new SerializedObject(_catalog);
            serializedCatalog.Update();
            SerializedProperty entries =
                serializedCatalog.FindProperty("entries");
            int index = entries.arraySize;
            entries.arraySize++;
            SerializedProperty entry =
                entries.GetArrayElementAtIndex(index);

            entry.FindPropertyRelative("id").stringValue = definition.Id;
            entry.FindPropertyRelative("format").intValue =
                (int)definition.Format;
            entry.FindPropertyRelative("androidAdUnitId").stringValue =
                definition.AndroidAdUnitId;
            entry.FindPropertyRelative("appleAdUnitId").stringValue =
                definition.AppleAdUnitId;
            entry.FindPropertyRelative("enabled").boolValue =
                definition.Enabled;
            entry.FindPropertyRelative("autoPreload").boolValue =
                definition.AutoPreload;
            entry.FindPropertyRelative("suppressWhenAdFree").boolValue =
                definition.SuppressWhenAdFree;
            entry.FindPropertyRelative("minimumIntervalSeconds").floatValue =
                (float)definition.MinimumInterval.TotalSeconds;
            entry.FindPropertyRelative("maxShowsPerSession").intValue =
                definition.MaxShowsPerSession;

            serializedCatalog.ApplyModifiedProperties();
            EditorUtility.SetDirty(_catalog);
            AdvertisingCatalogEditorUtility.Invalidate();
        }
    }
}
