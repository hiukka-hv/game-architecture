using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    internal readonly struct UINavigationPopupAuthoringResult
    {
        public GameObject Prefab { get; }
        public string Route { get; }

        public UINavigationPopupAuthoringResult(
            GameObject prefab,
            string route)
        {
            Prefab = prefab;
            Route = route;
        }
    }
}
