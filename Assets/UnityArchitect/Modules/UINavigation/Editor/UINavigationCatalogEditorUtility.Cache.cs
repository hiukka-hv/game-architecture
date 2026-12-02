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
    internal static partial class UINavigationCatalogEditorUtility
    {
        private static PopupOption[] GetOrCreateFilteredOptions(Type cacheKey)
        {
            if (PopupOptionCache.TryGetValue(cacheKey, out PopupOption[] cached))
            {
                return cached;
            }

            if (cacheKey == typeof(UnityUINavigationPopup))
            {
                cached = _popupSnapshot;
            }
            else
            {
                List<PopupOption> options = new List<PopupOption>();
                for (int index = 0; index < _popupSnapshot.Length; index++)
                {
                    PopupOption option = _popupSnapshot[index];
                    if (cacheKey.IsAssignableFrom(option.Target.GetType()))
                    {
                        options.Add(option);
                    }
                }

                cached = options.ToArray();
            }

            PopupOptionCache.Add(cacheKey, cached);
            return cached;
        }

        private static void EnsurePopupSnapshot()
        {
            if (_popupSnapshot != null)
            {
                return;
            }

            EditorApplication.delayCall -= RefreshCache;
            _refreshScheduled = false;
            _popupSnapshot = BuildPopupSnapshot();
            _popupSnapshotGeneration++;
            PopupOptionCache.Clear();
            PopupOwnerCache.Clear();
            RefreshKnownFilters();
        }

        private static void ScheduleCacheRefresh()
        {
            if (_refreshScheduled)
            {
                return;
            }

            _refreshScheduled = true;
            EditorApplication.delayCall += RefreshCache;
        }

        private static void ScheduleFilterRefresh()
        {
            if (_filterRefreshScheduled)
            {
                return;
            }

            _filterRefreshScheduled = true;
            EditorApplication.delayCall += RefreshFilteredOptions;
        }

        private static void RefreshCache()
        {
            EditorApplication.delayCall -= RefreshCache;
            EditorApplication.delayCall -= RefreshFilteredOptions;
            _refreshScheduled = false;
            _filterRefreshScheduled = false;
            _popupSnapshot = BuildPopupSnapshot();
            _popupSnapshotGeneration++;
            PopupOptionCache.Clear();
            PopupOwnerCache.Clear();
            RefreshKnownFilters();
        }

        private static void RefreshFilteredOptions()
        {
            EditorApplication.delayCall -= RefreshFilteredOptions;
            _filterRefreshScheduled = false;
            if (_popupSnapshot == null)
            {
                ScheduleCacheRefresh();
                return;
            }

            RefreshKnownFilters();
        }

        private static void RefreshKnownFilters()
        {
            foreach (Type filterType in KnownPopupFilterTypes)
            {
                GetOrCreateFilteredOptions(filterType);
            }
        }

        private static void HandleAddressablesModification(
            AddressableAssetSettings settings,
            AddressableAssetSettings.ModificationEvent modificationEvent,
            object eventData) => InvalidateCache();

        private static UndoPropertyModification[]
            HandlePostprocessModifications(UndoPropertyModification[] modifications)
        {
            for (int index = 0; index < modifications.Length; index++)
            {
                UnityEngine.Object target =
                    modifications[index].currentValue.target;
                if (target is UINavigationCatalog ||
                    target is UnityUINavigationPopup)
                {
                    InvalidateCache();
                    break;
                }
            }

            return modifications;
        }
    }
}
