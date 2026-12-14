using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    internal sealed class UINavigationPopupRegistrationRequest
    {
        public UINavigationCatalog Catalog { get; }
        public GameObject Prefab { get; }
        public AddressableAssetGroup Group { get; }
        public string Address { get; }
        public string Route { get; }
        public UINavigationLoadPolicy LoadPolicy { get; }
        public UINavigationPreloadMode PreloadMode { get; }

        public UINavigationPopupRegistrationRequest(
            UINavigationCatalog catalog,
            GameObject prefab,
            AddressableAssetGroup group,
            string address,
            string route,
            UINavigationLoadPolicy loadPolicy,
            UINavigationPreloadMode preloadMode)
        {
            Catalog = catalog;
            Prefab = prefab;
            Group = group;
            Address = address;
            Route = route;
            LoadPolicy = loadPolicy;
            PreloadMode = preloadMode;
        }
    }
}
