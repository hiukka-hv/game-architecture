using System;
using UnityEngine;
using UnityEngine.Serialization;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    /// <summary>
    /// One route in the catalog: its route id, resource key, load policy and preload mode.
    /// </summary>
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
            RequireValue(resourceKey, "resource key", catalogName, index);

            if (!Enum.IsDefined(typeof(UINavigationLoadPolicy), loadPolicy))
            {
                throw new InvalidOperationException(
                    $"UI Navigation catalog '{catalogName}' entry " +
                    $"'{DisplayName}' has unsupported load policy " +
                    $"'{loadPolicy}'.");
            }

            if (!Enum.IsDefined(typeof(UINavigationPreloadMode), preloadMode))
            {
                throw new InvalidOperationException(
                    $"UI Navigation catalog '{catalogName}' entry " +
                    $"'{DisplayName}' has unsupported preload mode " +
                    $"'{preloadMode}'.");
            }
        }

        private static void RequireValue(string value, string field, string catalogName, int index)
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
}
