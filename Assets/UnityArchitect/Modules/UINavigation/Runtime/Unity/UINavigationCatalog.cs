using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    public enum UINavigationLoadPolicy
    {
        ReleaseOnDismiss = 0,
        KeepAlive = 1
    }

    public enum UINavigationPreloadMode
    {
        None = 0,
        Asset = 1,
        WarmInstance = 2
    }

    [Serializable]
    public sealed class UINavigationCatalogEntry
    {
        [FormerlySerializedAs("id")]
        [SerializeField, HideInInspector]
        private string route;

        [SerializeField]
        private string displayName;

        [SerializeField, HideInInspector]
        private string resourceKey;

        [SerializeField]
        private UINavigationLoadPolicy loadPolicy =
            UINavigationLoadPolicy.KeepAlive;

        [FormerlySerializedAs("preload")]
        [SerializeField]
        private UINavigationPreloadMode preloadMode;

        public string Route => route;

        public string DisplayName =>
            string.IsNullOrWhiteSpace(displayName)
                ? route
                : displayName;

        public string ResourceKey => resourceKey;
        public UINavigationLayer Layer => UINavigationLayer.Popup;
        public UINavigationLoadPolicy LoadPolicy => loadPolicy;
        public UINavigationPreloadMode PreloadMode => preloadMode;

        internal void Validate(string catalogName, int index)
        {
            RequireValue(route, "route", catalogName, index);
            RequireValue(
                resourceKey,
                "resource key",
                catalogName,
                index);

            if (!Enum.IsDefined(
                    typeof(UINavigationLoadPolicy),
                    loadPolicy))
            {
                throw new InvalidOperationException(
                    $"UI Navigation catalog '{catalogName}' entry " +
                    $"'{DisplayName}' has unsupported load policy " +
                    $"'{loadPolicy}'.");
            }

            if (!Enum.IsDefined(
                    typeof(UINavigationPreloadMode),
                    preloadMode))
            {
                throw new InvalidOperationException(
                    $"UI Navigation catalog '{catalogName}' entry " +
                    $"'{DisplayName}' has unsupported preload mode " +
                    $"'{preloadMode}'.");
            }
        }

        private static void RequireValue(
            string value,
            string field,
            string catalogName,
            int index)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new InvalidOperationException(
                    $"UI Navigation catalog '{catalogName}' entry at " +
                    $"index {index} has no {field}.");
            }

            if (char.IsWhiteSpace(value[0]) ||
                char.IsWhiteSpace(value[value.Length - 1]))
            {
                throw new InvalidOperationException(
                    $"UI Navigation catalog '{catalogName}' entry at " +
                    $"index {index} has {field} with leading or trailing " +
                    "whitespace.");
            }
        }
    }

    [CreateAssetMenu(
        fileName = "UINavigationCatalog",
        menuName = "Unity Architect/UI Navigation/Catalog")]
    public sealed class UINavigationCatalog : ScriptableObject
    {
        [SerializeField]
        private List<UINavigationCatalogEntry> entries =
            new List<UINavigationCatalogEntry>();

        public IReadOnlyList<UINavigationCatalogEntry> Entries =>
            entries;

        public void Validate()
        {
            if (entries == null)
            {
                throw new InvalidOperationException(
                    $"UI Navigation catalog '{name}' has no entry list.");
            }

            HashSet<string> routes =
                new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> resourceKeys =
                new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < entries.Count; index++)
            {
                UINavigationCatalogEntry entry = entries[index]
                    ?? throw new InvalidOperationException(
                        $"UI Navigation catalog '{name}' has a missing " +
                        $"entry at index {index}.");

                entry.Validate(name, index);

                if (!routes.Add(entry.Route))
                {
                    throw new InvalidOperationException(
                        $"UI Navigation catalog '{name}' contains duplicate " +
                        $"route '{entry.Route}'.");
                }

                if (!resourceKeys.Add(entry.ResourceKey))
                {
                    throw new InvalidOperationException(
                        $"UI Navigation catalog '{name}' references " +
                        $"resource '{entry.ResourceKey}' more than once in " +
                        $"layer '{entry.Layer}'.");
                }
            }
        }
    }
}
