using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    [InitializeOnLoad]
    internal static partial class UINavigationCatalogEditorUtility
    {
        private static readonly Dictionary<Type, PopupOption[]>
            PopupOptionCache = new Dictionary<Type, PopupOption[]>();
        private static readonly Dictionary<int, PopupOption[]>
            PopupOwnerCache = new Dictionary<int, PopupOption[]>();
        private static readonly HashSet<Type> KnownPopupFilterTypes =
            new HashSet<Type>
            {
                typeof(UnityUINavigationPopup)
            };

        private static PopupOption[] _popupSnapshot;
        private static bool _refreshScheduled;
        private static bool _filterRefreshScheduled;
        private static int _popupSnapshotGeneration;

        static UINavigationCatalogEditorUtility()
        {
            EditorApplication.projectChanged += InvalidateCache;
            AddressableAssetSettings.OnModificationGlobal +=
                HandleAddressablesModification;
            Undo.undoRedoPerformed += InvalidateCache;
            Undo.postprocessModifications += HandlePostprocessModifications;
            ScheduleCacheRefresh();
        }

        public static bool TryGetCachedPopupOptions(Type requiredTargetType, out PopupOption[] options)
        {
            Type cacheKey = requiredTargetType
                ?? typeof(UnityUINavigationPopup);

            if (!typeof(UnityUINavigationPopup).IsAssignableFrom(cacheKey))
            {
                options = Array.Empty<PopupOption>();
                return true;
            }

            if (_popupSnapshot == null)
            {
                options = Array.Empty<PopupOption>();
                KnownPopupFilterTypes.Add(cacheKey);
                ScheduleCacheRefresh();
                return false;
            }

            if (PopupOptionCache.TryGetValue(cacheKey, out options))
            {
                return true;
            }

            KnownPopupFilterTypes.Add(cacheKey);
            options = Array.Empty<PopupOption>();
            ScheduleFilterRefresh();
            return false;
        }

        public static PopupOption[] GetPopupOptions(Type requiredTargetType)
        {
            Type cacheKey = requiredTargetType
                ?? typeof(UnityUINavigationPopup);

            if (!typeof(UnityUINavigationPopup).IsAssignableFrom(cacheKey))
            {
                return Array.Empty<PopupOption>();
            }

            EnsurePopupSnapshot();
            KnownPopupFilterTypes.Add(cacheKey);
            return GetOrCreateFilteredOptions(cacheKey);
        }

        private static PopupOption[] BuildPopupSnapshot()
        {
            string[] catalogGuids = AssetDatabase.FindAssets("t:UINavigationCatalog");
            Array.Sort(catalogGuids, StringComparer.Ordinal);
            UINavigationCatalog[] catalogs = new UINavigationCatalog[catalogGuids.Length];
            for (int index = 0; index < catalogs.Length; index++)
            {
                catalogs[index] = AssetDatabase.LoadAssetAtPath<UINavigationCatalog>(
                    AssetDatabase.GUIDToAssetPath(catalogGuids[index]));
            }

            return GetCatalogPopupOptions(catalogs);
        }

        public static GameObject GetPrefabAssetRoot(UnityUINavigationPopup target)
        {
            if (target == null)
            {
                return null;
            }

            if (EditorUtility.IsPersistent(target))
            {
                return target.transform.root.gameObject;
            }

            PrefabStage stage =
                PrefabStageUtility.GetPrefabStage(target.gameObject);

            if (stage != null && !string.IsNullOrEmpty(stage.assetPath))
            {
                return AssetDatabase.LoadAssetAtPath<GameObject>(stage.assetPath);
            }

            UnityUINavigationPopup assetTarget =
                PrefabUtility.GetCorrespondingObjectFromSource(target);
            return assetTarget != null
                ? assetTarget.transform.root.gameObject
                : null;
        }

        public static void InvalidateCache()
        {
            _popupSnapshot = null;
            PopupOptionCache.Clear();
            PopupOwnerCache.Clear();
            EditorApplication.delayCall -= RefreshFilteredOptions;
            _filterRefreshScheduled = false;
            ScheduleCacheRefresh();
        }

        public static GameObject LoadPrefab(string resourceKey)
        {
            if (string.IsNullOrWhiteSpace(resourceKey))
            {
                return null;
            }

            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.Settings;
            if (!TryResolveAddressableEntry(settings, resourceKey, out AddressableAssetEntry entry))
            {
                return null;
            }

            return AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(entry.guid));
        }

        private static List<GameObject>
            FindSelectedPopupPrefabs(List<string> warnings)
        {
            List<GameObject> result = new List<GameObject>();

            UnityEngine.Object[] selected = Selection.objects;
            HashSet<string> visited =
                new HashSet<string>(StringComparer.Ordinal);

            for (int selectionIndex = 0;
                 selectionIndex < selected.Length;
                 selectionIndex++)
            {
                string path = AssetDatabase.GetAssetPath(selected[selectionIndex]);
                GameObject prefab =
                    AssetDatabase.LoadAssetAtPath<GameObject>(path);

                if (prefab == null)
                {
                    continue;
                }

                string guid = AssetDatabase.AssetPathToGUID(path);

                if (string.IsNullOrEmpty(guid) || !visited.Add(guid))
                {
                    continue;
                }

                UnityUINavigationPopup[] targets =
                    prefab.GetComponentsInChildren<
                        UnityUINavigationPopup>(true);

                if (targets.Length != 1)
                {
                    warnings.Add(
                        $"Skipped '{path}': prefab " +
                        $"contains {targets.Length} " +
                        "UnityUINavigationPopup components; exactly one " +
                        "is required.");
                    continue;
                }

                result.Add(prefab);
            }

            result.Sort((left, right) => string.Compare( left.name, right.name, StringComparison.OrdinalIgnoreCase));
            return result;
        }

        internal static object GetPopupSnapshotForTests()
        {
            EnsurePopupSnapshot();
            return _popupSnapshot;
        }

        internal static int GetPopupSnapshotGenerationForTests()
        {
            EnsurePopupSnapshot();
            return _popupSnapshotGeneration;
        }

        internal readonly struct PopupOption
        {
            public string Route { get; }
            public string Label { get; }
            public string Detail { get; }
            public GameObject Prefab { get; }
            public UnityUINavigationPopup Target { get; }
            public UINavigationCatalog Catalog { get; }
            public int EntryIndex { get; }
            public string ResourceKey { get; }

            public PopupOption(
                string route,
                string label,
                string detail,
                GameObject prefab,
                UnityUINavigationPopup target,
                UINavigationCatalog catalog,
                int entryIndex,
                string resourceKey)
            {
                Route = route;
                Label = label;
                Detail = detail;
                Prefab = prefab;
                Target = target;
                Catalog = catalog;
                EntryIndex = entryIndex;
                ResourceKey = resourceKey;
            }
        }
    }
}
