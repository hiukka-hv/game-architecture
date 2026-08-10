using System;
using System.Collections.Generic;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    internal sealed partial class UnityUINavigationTargetProvider
    {
        private void ValidateRootCoverage()
        {
            if (_catalogEntries.Count > 0 && _popupRoot == null)
            {
                throw new InvalidOperationException(
                    "Addressable popup entries require a Popup Root on " +
                    "UnityUINavigationInstaller.");
            }
        }

        private static Dictionary<TargetKey, UnityUINavigationTarget>
            BuildResidentIndex(
            UnityUINavigationScreen[] targets,
            string initialScreenRoute,
            int popupBaseSortingOrder)
        {
            Dictionary<TargetKey, UnityUINavigationTarget> result =
                new Dictionary<TargetKey, UnityUINavigationTarget>(
                    targets.Length);
            bool initialScreenFound = false;

            for (int index = 0; index < targets.Length; index++)
            {
                UnityUINavigationScreen target = targets[index]
                    ?? throw new InvalidOperationException(
                        $"Resident UI Navigation target at index {index} " +
                        "is missing.");

                target.ValidateConfiguration();
                TargetKey key = new TargetKey(target.Layer, target.Route);

                if (!result.TryAdd(key, target))
                {
                    throw new InvalidOperationException(
                        $"Resident UI Navigation contains duplicate " +
                        $"{target.Layer} route '{target.Route}'.");
                }

                bool isInitial =
                    target.Layer == UINavigationLayer.Screen &&
                    string.Equals(
                        target.Route,
                        initialScreenRoute,
                        StringComparison.Ordinal);

                target.InitializeVisualState(
                    isInitial,
                    popupBaseSortingOrder);
                initialScreenFound |= isInitial;
            }

            if (!initialScreenFound)
            {
                throw new InvalidOperationException(
                    $"UI Navigation initial screen route " +
                    $"'{initialScreenRoute}' must be a resident target.");
            }

            return result;
        }

        private static Dictionary<TargetKey, UINavigationCatalogEntry>
            BuildCatalogIndex(UINavigationCatalog[] catalogs)
        {
            Dictionary<TargetKey, UINavigationCatalogEntry> result =
                new Dictionary<TargetKey, UINavigationCatalogEntry>();
            HashSet<string> resourceKeys =
                new HashSet<string>(StringComparer.Ordinal);

            for (int catalogIndex = 0;
                 catalogIndex < catalogs.Length;
                 catalogIndex++)
            {
                UINavigationCatalog catalog = catalogs[catalogIndex]
                    ?? throw new InvalidOperationException(
                        $"UI Navigation catalog at index {catalogIndex} " +
                        "is missing.");

                catalog.Validate();

                for (int entryIndex = 0;
                     entryIndex < catalog.Entries.Count;
                     entryIndex++)
                {
                    UINavigationCatalogEntry entry =
                        catalog.Entries[entryIndex];
                    TargetKey key = new TargetKey(entry.Layer, entry.Route);

                    if (!result.TryAdd(key, entry))
                    {
                        throw new InvalidOperationException(
                            $"UI Navigation catalogs contain duplicate " +
                            $"{entry.Layer} route '{entry.Route}'.");
                    }

                    if (!resourceKeys.Add(entry.ResourceKey))
                    {
                        throw new InvalidOperationException(
                            $"UI Navigation catalogs reference Addressable " +
                            $"resource '{entry.ResourceKey}' more than once. " +
                            "Each popup prefab must have one catalog owner.");
                    }
                }
            }

            return result;
        }

        private static void ValidateNoRouteCollisions(
            Dictionary<TargetKey, UnityUINavigationTarget> residentTargets,
            Dictionary<TargetKey, UINavigationCatalogEntry> catalogEntries)
        {
            foreach (TargetKey key in catalogEntries.Keys)
            {
                if (residentTargets.ContainsKey(key))
                {
                    throw new InvalidOperationException(
                        $"UI Navigation route '{key.Route}' ({key.Layer}) " +
                        "is registered by both a resident target and an " +
                        "Addressable catalog.");
                }
            }
        }
    }
}
