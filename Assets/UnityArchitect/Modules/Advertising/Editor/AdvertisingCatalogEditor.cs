using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.Editor
{
    [CustomEditor(typeof(AdvertisingCatalog))]
    public sealed class AdvertisingCatalogEditor : UnityEditor.Editor
    {
        private SerializedProperty _placements;
        private SerializedProperty _removalPackages;

        private void OnEnable()
        {
            _placements = serializedObject.FindProperty("placements");
            _removalPackages = serializedObject.FindProperty(
                "removalPackages");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.HelpBox(
                "The catalog is the explicit runtime index. Each referenced " +
                "placement asset owns its provider, ad-unit IDs, behavior, " +
                "and provider-specific settings.",
                MessageType.Info);

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                EditorGUILayout.PropertyField(
                    _placements,
                    new GUIContent("Placements"),
                    true);
                EditorGUILayout.PropertyField(
                    _removalPackages,
                    new GUIContent("Remove Ads Packages"),
                    true);
            }

            serializedObject.ApplyModifiedProperties();
            EditorGUILayout.Space(8f);

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(
                            "Create Placement...",
                            GUILayout.Height(30f)))
                    {
                        PopupWindow.Show(
                            GUILayoutUtility.GetLastRect(),
                            new AdvertisingPlacementCreatePopup(
                                (AdvertisingCatalog)target));
                    }

                    if (GUILayout.Button(
                            "Create Remove Ads Package...",
                            GUILayout.Height(30f)))
                    {
                        PopupWindow.Show(
                            GUILayoutUtility.GetLastRect(),
                            new AdvertisingRemovalPackageCreatePopup(
                                (AdvertisingCatalog)target));
                    }
                }
            }

            if (GUILayout.Button(
                    "Validate Catalog",
                    GUILayout.Height(30f)))
            {
                ValidateCatalog();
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
                    ? "Placements, providers, platform IDs, and Remove Ads packages are valid."
                    : string.Join("\n\n", errors),
                "OK");
        }
    }

    internal sealed class AdvertisingPlacementCreatePopup :
        PopupWindowContent
    {
        private const float Width = 470f;
        private const float Height = 430f;

        private readonly AdvertisingCatalog _catalog;
        private readonly UnityAdvertisingProviderFactoryAsset[] _providers;
        private readonly string[] _providerNames;
        private int _providerIndex;
        private string _placementId = string.Empty;
        private AdvertisingFormat _format = AdvertisingFormat.Interstitial;
        private bool _sameAdUnitId;
        private string _androidAdUnitId = string.Empty;
        private string _appleAdUnitId = string.Empty;
        private bool _enabled = true;
        private bool _autoPreload = true;
        private bool _removable = true;
        private float _minimumIntervalSeconds;
        private int _maxShowsPerSession;
        private string _error = string.Empty;

        public AdvertisingPlacementCreatePopup(AdvertisingCatalog catalog)
        {
            _catalog = catalog
                ? catalog
                : throw new ArgumentNullException(nameof(catalog));
            _providers = LoadProviders();
            _providerNames = new string[_providers.Length];

            for (int index = 0; index < _providers.Length; index++)
            {
                _providerNames[index] = _providers[index].name;
            }
        }

        public override Vector2 GetWindowSize()
        {
            return new Vector2(Width, Height);
        }

        public override void OnGUI(Rect rect)
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField(
                "Create Advertising Placement",
                EditorStyles.boldLabel);

            if (_providers.Length == 0)
            {
                EditorGUILayout.HelpBox(
                    "Create a provider factory asset before creating a placement.",
                    MessageType.Error);
                return;
            }

            _providerIndex = EditorGUILayout.Popup(
                "Provider",
                _providerIndex,
                _providerNames);
            _placementId = EditorGUILayout.TextField(
                "Placement ID",
                _placementId);
            EditorGUI.BeginChangeCheck();
            _format = (AdvertisingFormat)EditorGUILayout.EnumPopup(
                "Format",
                _format);

            if (EditorGUI.EndChangeCheck() &&
                _format == AdvertisingFormat.Rewarded)
            {
                _removable = false;
            }

            _sameAdUnitId = EditorGUILayout.Toggle(
                "Same Ad Unit ID",
                _sameAdUnitId);
            _androidAdUnitId = EditorGUILayout.TextField(
                _sameAdUnitId ? "Ad Unit ID" : "Android Ad Unit ID",
                _androidAdUnitId);

            if (!_sameAdUnitId)
            {
                _appleAdUnitId = EditorGUILayout.TextField(
                    "Apple Ad Unit ID",
                    _appleAdUnitId);
            }

            _enabled = EditorGUILayout.Toggle("Enabled", _enabled);
            _autoPreload = EditorGUILayout.Toggle(
                "Auto Preload",
                _autoPreload);
            _removable = EditorGUILayout.Toggle("Removable", _removable);
            _minimumIntervalSeconds = EditorGUILayout.FloatField(
                "Minimum Interval (s)",
                _minimumIntervalSeconds);
            _maxShowsPerSession = EditorGUILayout.IntField(
                "Max Shows Per Session",
                _maxShowsPerSession);

            if (!string.IsNullOrEmpty(_error))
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
                           string.IsNullOrWhiteSpace(_placementId)))
                {
                    if (GUILayout.Button("Create", GUILayout.Height(28f)))
                    {
                        TryCreate();
                    }
                }
            }
        }

        private void TryCreate()
        {
            UnityAdvertisingProviderFactoryAsset provider =
                _providers[_providerIndex];
            string appleId = _sameAdUnitId
                ? _androidAdUnitId
                : _appleAdUnitId;
            string conflict =
                AdvertisingCatalogEditorUtility.FindPlacementConflict(
                    _placementId,
                    _androidAdUnitId,
                    appleId,
                    provider);

            if (!string.IsNullOrEmpty(conflict))
            {
                _error = conflict;
                return;
            }

            string path = ChooseAssetPath(
                _catalog,
                _placementId);

            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            AdvertisingPlacementAsset placement =
                ScriptableObject.CreateInstance(provider.PlacementAssetType)
                    as AdvertisingPlacementAsset;

            if (placement == null)
            {
                _error =
                    $"Provider '{provider.name}' returned an invalid placement type.";
                return;
            }

            bool addedToCatalog = false;

            try
            {
                var serialized = new SerializedObject(placement);
                serialized.FindProperty("id").stringValue =
                    _placementId.Trim();
                serialized.FindProperty("provider").objectReferenceValue =
                    provider;
                serialized.FindProperty("format").intValue = (int)_format;
                serialized.FindProperty("androidAdUnitId").stringValue =
                    _androidAdUnitId.Trim();
                serialized.FindProperty("appleAdUnitId").stringValue =
                    appleId.Trim();
                serialized.FindProperty("enabled").boolValue = _enabled;
                serialized.FindProperty("autoPreload").boolValue =
                    _autoPreload;
                serialized.FindProperty("removable").boolValue = _removable;
                serialized.FindProperty("minimumIntervalSeconds").floatValue =
                    _minimumIntervalSeconds;
                serialized.FindProperty("maxShowsPerSession").intValue =
                    _maxShowsPerSession;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                placement.Validate();
                AssetDatabase.CreateAsset(placement, path);
                Undo.RegisterCreatedObjectUndo(
                    placement,
                    "Create Advertising Placement");
                AddReference(_catalog, "placements", placement);
                addedToCatalog = true;
                AssetDatabase.SaveAssets();
                AdvertisingCatalogEditorUtility.Invalidate();
                Selection.activeObject = placement;
                editorWindow.Close();
            }
            catch (Exception exception)
            {
                _error = exception.Message;

                if (addedToCatalog)
                {
                    RemoveReference(_catalog, "placements", placement);
                }

                if (AssetDatabase.Contains(placement))
                {
                    AssetDatabase.DeleteAsset(
                        AssetDatabase.GetAssetPath(placement));
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(placement);
                }
            }
        }

        private static UnityAdvertisingProviderFactoryAsset[] LoadProviders()
        {
            string[] guids = AssetDatabase.FindAssets(
                "t:UnityAdvertisingProviderFactoryAsset");
            var providers =
                new List<UnityAdvertisingProviderFactoryAsset>(guids.Length);

            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index]);
                UnityAdvertisingProviderFactoryAsset provider =
                    AssetDatabase.LoadAssetAtPath<
                        UnityAdvertisingProviderFactoryAsset>(path);

                if (provider != null)
                {
                    providers.Add(provider);
                }
            }

            providers.Sort(
                (left, right) => string.Compare(
                    left.name,
                    right.name,
                    StringComparison.OrdinalIgnoreCase));
            return providers.ToArray();
        }

        internal static string ChooseAssetPath(
            UnityEngine.Object owner,
            string defaultName)
        {
            string ownerPath = AssetDatabase.GetAssetPath(owner);
            string directory = string.IsNullOrEmpty(ownerPath)
                ? "Assets"
                : Path.GetDirectoryName(ownerPath)?.Replace('\\', '/');
            return EditorUtility.SaveFilePanelInProject(
                "Create Advertising Asset",
                defaultName,
                "asset",
                "Choose where to save the advertising asset.",
                string.IsNullOrEmpty(directory) ? "Assets" : directory);
        }

        internal static void AddReference(
            AdvertisingCatalog catalog,
            string propertyName,
            UnityEngine.Object value)
        {
            Undo.RecordObject(catalog, "Add Advertising Asset");
            var serialized = new SerializedObject(catalog);
            serialized.Update();
            SerializedProperty array = serialized.FindProperty(propertyName);
            int index = array.arraySize;
            array.arraySize++;
            array.GetArrayElementAtIndex(index).objectReferenceValue = value;
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(catalog);
        }

        internal static void RemoveReference(
            AdvertisingCatalog catalog,
            string propertyName,
            UnityEngine.Object value)
        {
            Undo.RecordObject(catalog, "Rollback Advertising Asset");
            var serialized = new SerializedObject(catalog);
            serialized.Update();
            SerializedProperty array = serialized.FindProperty(propertyName);

            for (int index = array.arraySize - 1; index >= 0; index--)
            {
                SerializedProperty element = array.GetArrayElementAtIndex(index);

                if (element.objectReferenceValue != value)
                {
                    continue;
                }

                int previousSize = array.arraySize;
                array.DeleteArrayElementAtIndex(index);

                if (array.arraySize == previousSize)
                {
                    array.DeleteArrayElementAtIndex(index);
                }

                break;
            }

            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(catalog);
        }
    }

    internal sealed class AdvertisingRemovalPackageCreatePopup :
        PopupWindowContent
    {
        private const float Width = 470f;
        private const float Height = 410f;

        private readonly AdvertisingCatalog _catalog;
        private readonly bool[] _selected;
        private string _entitlementId = string.Empty;
        private Vector2 _scroll;
        private string _error = string.Empty;

        public AdvertisingRemovalPackageCreatePopup(
            AdvertisingCatalog catalog)
        {
            _catalog = catalog
                ? catalog
                : throw new ArgumentNullException(nameof(catalog));
            _selected = new bool[catalog.Placements.Count];
        }

        public override Vector2 GetWindowSize()
        {
            return new Vector2(Width, Height);
        }

        public override void OnGUI(Rect rect)
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField(
                "Create Remove Ads Package",
                EditorStyles.boldLabel);
            _entitlementId = EditorGUILayout.TextField(
                "Entitlement ID",
                _entitlementId);
            EditorGUILayout.LabelField(
                "Removed Placements",
                EditorStyles.boldLabel);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            for (int index = 0;
                 index < _catalog.Placements.Count;
                 index++)
            {
                AdvertisingPlacementAsset placement =
                    _catalog.Placements[index];

                if (placement == null || !placement.IsRemovable)
                {
                    continue;
                }

                _selected[index] = EditorGUILayout.ToggleLeft(
                    $"{placement.Id} ({placement.Format})",
                    _selected[index]);
            }

            EditorGUILayout.EndScrollView();

            if (!string.IsNullOrEmpty(_error))
            {
                EditorGUILayout.HelpBox(_error, MessageType.Error);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Cancel", GUILayout.Height(28f)))
                {
                    editorWindow.Close();
                }

                using (new EditorGUI.DisabledScope(
                           string.IsNullOrWhiteSpace(_entitlementId)))
                {
                    if (GUILayout.Button("Create", GUILayout.Height(28f)))
                    {
                        TryCreate();
                    }
                }
            }
        }

        private void TryCreate()
        {
            string normalizedEntitlementId = _entitlementId.Trim();

            for (int index = 0;
                 index < _catalog.RemovalPackages.Count;
                 index++)
            {
                AdvertisingRemovalPackageAsset existing =
                    _catalog.RemovalPackages[index];

                if (existing != null &&
                    string.Equals(
                        existing.EntitlementId?.Trim(),
                        normalizedEntitlementId,
                        StringComparison.Ordinal))
                {
                    _error =
                        $"Entitlement '{normalizedEntitlementId}' already has a Remove Ads package in this catalog.";
                    return;
                }
            }

            var placements = new List<AdvertisingPlacementAsset>();

            for (int index = 0; index < _selected.Length; index++)
            {
                if (_selected[index])
                {
                    placements.Add(_catalog.Placements[index]);
                }
            }

            if (placements.Count == 0)
            {
                _error = "Select at least one removable placement.";
                return;
            }

            string path = AdvertisingPlacementCreatePopup.ChooseAssetPath(
                _catalog,
                normalizedEntitlementId);

            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            var package =
                ScriptableObject.CreateInstance<
                    AdvertisingRemovalPackageAsset>();

            bool addedToCatalog = false;

            try
            {
                var serialized = new SerializedObject(package);
                serialized.FindProperty("entitlementId").stringValue =
                    normalizedEntitlementId;
                SerializedProperty removed = serialized.FindProperty(
                    "removedPlacements");
                removed.arraySize = placements.Count;

                for (int index = 0; index < placements.Count; index++)
                {
                    removed.GetArrayElementAtIndex(index)
                        .objectReferenceValue = placements[index];
                }

                serialized.ApplyModifiedPropertiesWithoutUndo();
                package.Validate();
                AssetDatabase.CreateAsset(package, path);
                Undo.RegisterCreatedObjectUndo(
                    package,
                    "Create Remove Ads Package");
                AdvertisingPlacementCreatePopup.AddReference(
                    _catalog,
                    "removalPackages",
                    package);
                addedToCatalog = true;
                AssetDatabase.SaveAssets();
                AdvertisingCatalogEditorUtility.Invalidate();
                Selection.activeObject = package;
                editorWindow.Close();
            }
            catch (Exception exception)
            {
                _error = exception.Message;

                if (addedToCatalog)
                {
                    AdvertisingPlacementCreatePopup.RemoveReference(
                        _catalog,
                        "removalPackages",
                        package);
                }

                if (AssetDatabase.Contains(package))
                {
                    AssetDatabase.DeleteAsset(
                        AssetDatabase.GetAssetPath(package));
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(package);
                }
            }
        }
    }
}
