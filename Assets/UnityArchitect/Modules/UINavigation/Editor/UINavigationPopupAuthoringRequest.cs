using System;
using UnityEditor.AddressableAssets.Settings;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    internal sealed class UINavigationPopupAuthoringRequest
    {
        public UINavigationPopupAuthoringMode Mode { get; }
        public UINavigationCatalog Catalog { get; }
        public string PopupName { get; }
        public string Route { get; }
        public string PrefabPath { get; }
        public string Address { get; }
        public AddressableAssetGroup Group { get; }
        public Type PopupType { get; }
        public Type ViewType { get; }
        public Type BinderType { get; }
        public Type TransitionType { get; }
        public UINavigationLoadPolicy LoadPolicy { get; }
        public UINavigationPreloadMode PreloadMode { get; }

        public UINavigationPopupAuthoringRequest(
            UINavigationPopupAuthoringMode mode,
            UINavigationCatalog catalog,
            string popupName,
            string route,
            string prefabPath,
            string address,
            AddressableAssetGroup group,
            Type popupType,
            Type viewType,
            Type binderType,
            Type transitionType,
            UINavigationLoadPolicy loadPolicy,
            UINavigationPreloadMode preloadMode)
        {
            Mode = mode;
            Catalog = catalog;
            PopupName = popupName;
            Route = route;
            PrefabPath = prefabPath;
            Address = address;
            Group = group;
            PopupType = popupType;
            ViewType = viewType;
            BinderType = binderType;
            TransitionType = transitionType;
            LoadPolicy = loadPolicy;
            PreloadMode = preloadMode;
        }
    }
}
