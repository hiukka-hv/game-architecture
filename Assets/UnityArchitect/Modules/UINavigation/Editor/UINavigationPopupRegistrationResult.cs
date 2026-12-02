using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    internal readonly struct UINavigationPopupRegistrationResult
    {
        public GameObject Prefab { get; }
        public string Route { get; }
        public bool Added { get; }
        public bool CreatedAddressableEntry { get; }

        public UINavigationPopupRegistrationResult(
            GameObject prefab,
            string route,
            bool added,
            bool createdAddressableEntry)
        {
            Prefab = prefab;
            Route = route;
            Added = added;
            CreatedAddressableEntry = createdAddressableEntry;
        }
    }
}
