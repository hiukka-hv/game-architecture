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

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            if (property.propertyType != SerializedPropertyType.String)
            {
                EditorGUI.HelpBox(EditorGUI.IndentedRect(position), SchemaErrorContent.text, MessageType.Error);
                EditorGUI.EndProperty();
                return;
            }

            using (var contentScope = new EditorUiProperty.ContentScope(position))
            {
                DrawSelector(contentScope.Position, property, label);
            }

            EditorGUI.EndProperty();
        }

        private void DrawSelector(Rect position, SerializedProperty property, GUIContent label)
        {
            FieldState field = ReadFieldState(property);
            EditorUiProperty.SelectorState state = GetSelectorState(field);
            EditorUiProperty.UpdateSelectorContent(
                _selectorContent,
                field.Current,
                GetPlaceholder(field),
                state,
                GetTooltip(field));
            EditorUiProperty.Layout layout = EditorUiProperty.CalculateLayout(
                position,
                EditorGUIUtility.singleLineHeight,
                EditorUiProperty.GetLabelWidth(label),
                false,
                0f);

            if (layout.Label.width > 0f)
            {
                EditorGUI.LabelField(layout.Label, label);
            }

            bool busy = EditorApplication.isCompiling || EditorApplication.isUpdating;

            using (EditorUiProperty.AuthoringBusyScope(busy))
            {
                bool enabled = field.ConfigReady && (field.Config == null || field.CatalogReady && !field.CatalogError);

                if (EditorUiProperty.DrawSelector(layout.Control, _selectorContent, state, enabled))
                {
                    OpenSelection(layout.Control, property, field);
                }
            }
        }

        private static FieldState ReadFieldState(SerializedProperty property)
        {
            bool configReady = LocalizationConfigEditorUtility.TryGetActiveConfig(out LocalizationConfig config);
            LocalizationKeyCatalogSnapshot snapshot = null;
            bool catalogReady = configReady && config != null && LocalizationKeyCatalogCache.TryGet(config, out snapshot);
            bool mixed = property.hasMultipleDifferentValues;
            return new FieldState(
                configReady,
                config,
                catalogReady,
                snapshot,
                mixed,
                mixed ? string.Empty : property.stringValue ?? string.Empty);
        }

        private static EditorUiProperty.SelectorState GetSelectorState(FieldState field)
        {
            if (field.Mixed)
            {
                return EditorUiProperty.SelectorState.Mixed;
            }

            if (field.CatalogError)
            {
                return EditorUiProperty.SelectorState.Error;
            }

            if (!field.ConfigReady || field.Config != null && !field.CatalogReady)
            {
                return EditorUiProperty.SelectorState.Loading;
            }

            if (field.Config == null && field.Current.Length > 0)
            {
                return EditorUiProperty.SelectorState.Error;
            }

            if (field.Current.Length == 0)
            {
                return EditorUiProperty.SelectorState.Empty;
            }

            return field.Missing ? EditorUiProperty.SelectorState.Missing : EditorUiProperty.SelectorState.Normal;
        }

        private string GetTooltip(FieldState field)
        {
            if (field.CatalogError)
            {
                return field.Snapshot.Error;
            }

            if (field.Missing)
            {
                return GetMissingTooltip(field.Current);
            }

            if (field.CatalogReady && field.Current.Length > 0)
            {
                return field.Snapshot.FallbackValues[field.Current];
            }

            if (field.Config == null)
            {
                return "Open Localization Manager and choose an active config.";
            }

            return field.CatalogReady ? field.Snapshot.SourcePath : "Localization catalog is loading.";
        }

        private static string GetPlaceholder(FieldState field)
        {
            if (field.CatalogError)
            {
                return "Catalog error";
            }

            return field.ConfigReady && field.Config == null ? "Choose config…" : "None";
        }

        private static void OpenSelection(Rect control, SerializedProperty property, FieldState field)
        {
            LocalizationConfig config = field.Config;

            if (config == null)
            {
                LocalizationManagerWindow.Open();
                return;
            }

            UnityEngine.Object[] targets = property.serializedObject.targetObjects;
            string propertyPath = property.propertyPath;
            property.serializedObject.ApplyModifiedProperties();
            var targetsSnapshot = new EditorUiSelectionSnapshot(targets);
            var configSnapshot = new EditorUiSelectionSnapshot(config);
            PopupWindow.Show(
                control,
                new LocalizationKeyPicker(
                    config,
                    field.Snapshot,
                    field.Current,
                    selected => ApplySelection(
                        targets,
                        propertyPath,
                        selected,
                        config,
                        targetsSnapshot,
                        configSnapshot)));
        }

        private readonly struct FieldState
        {
            public FieldState(
                bool configReady,
                LocalizationConfig config,
                bool catalogReady,
                LocalizationKeyCatalogSnapshot snapshot,
                bool mixed,
                string current)
            {
                ConfigReady = configReady;
                Config = config;
                CatalogReady = catalogReady;
                Snapshot = snapshot;
                Mixed = mixed;
                Current = current;
            }

            public bool ConfigReady { get; }
            public LocalizationConfig Config { get; }
            public bool CatalogReady { get; }
            public LocalizationKeyCatalogSnapshot Snapshot { get; }
            public bool Mixed { get; }
            public string Current { get; }
            public bool CatalogError => CatalogReady && !string.IsNullOrEmpty(Snapshot.Error);

            public bool Missing =>
                CatalogReady && !CatalogError && Current.Length > 0 && !Snapshot.FallbackValues.ContainsKey(Current);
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
                if (!string.IsNullOrEmpty(key) && !LocalizationConfigEditorUtility.GetSelectableKeys(config).Contains(key))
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

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.String)
            {
                return EditorUiProperty.GetHelpBoxHeight(SchemaErrorContent, EditorUiProperty.GetCurrentContentWidth());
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
            if (string.Equals(_cachedMissingValue, value, StringComparison.Ordinal))
            {
                return _cachedMissingTooltip;
            }

            _cachedMissingValue = value;
            _cachedMissingTooltip =
                $"Localization key '{value}' is not in the active config.";
            return _cachedMissingTooltip;
        }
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

        public static bool TryGet(LocalizationConfig config, out LocalizationKeyCatalogSnapshot snapshot)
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

        private static void ScheduleBuild(LocalizationConfig config, int instanceId, int generation)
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

        private static LocalizationKeyCatalogSnapshot BuildSnapshot(LocalizationConfig config)
        {
            try
            {
                LocalizationEditorDocument document =
                    LocalizationConfigEditorUtility.ReadDocument(config);
                LocalizationEditorLocale fallback =
                    document.FindLocale(document.FallbackLocale);
                List<string> keys = LocalizationConfigEditorUtility.GetSelectableKeys(config);
                var fallbackValues = new Dictionary<string, string>(keys.Count, StringComparer.Ordinal);
                for (int index = 0; index < keys.Count; index++)
                {
                    string key = keys[index];
                    fallbackValues[key] = fallback?.FindEntry(key)?.Value ??
                        FindExtensionValue(config, key);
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

        private static string FindExtensionValue(LocalizationConfig config, string key)
        {
            if (config.IsExtension)
            {
                return string.Empty;
            }

            foreach (LocalizationConfig extension in LocalizationConfigEditorUtility.FindConfigs(true))
            {
                string value = LocalizationConfigEditorUtility.GetFallbackValue(extension, key);
                if (value.Length > 0)
                {
                    return value;
                }
            }

            return string.Empty;
        }

        private static UndoPropertyModification[] OnPostprocessModifications(UndoPropertyModification[] modifications)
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
                    // An extension's keys appear in the main config's list, so its edits refresh every list.
                    if (config.IsExtension)
                    {
                        InvalidateAll();
                    }
                    else
                    {
                        Invalidate(config);
                    }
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
