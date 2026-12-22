using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    internal static class UnityAutomationPlayTargets
    {
        public static GameObject Find(string target, out string problem)
        {
            List<GameObject> matches = ActiveObjects()
                .Where(candidate => Matches(PathOf(candidate.transform), target))
                .ToList();
            problem = matches.Count == 1 ? null
                : matches.Count == 0 ? $"no active object matches '{target}'"
                : $"{matches.Count} active objects match '{target}'; give more of its path";
            return matches.Count == 1 ? matches[0] : null;
        }

        public static string Click(GameObject target)
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                return "the scene has no active EventSystem";
            }

            if (!(target.transform is RectTransform rect))
            {
                return $"'{target.name}' is not a UI object";
            }

            Canvas canvas = target.GetComponentInParent<Canvas>();
            Camera camera = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null
                : canvas.worldCamera;
            Canvas.ForceUpdateCanvases();
            Vector2 position = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
            var pointer = new PointerEventData(eventSystem)
            {
                button = PointerEventData.InputButton.Left,
                eligibleForClick = true,
                position = position,
                pressPosition = position
            };
            var hits = new List<RaycastResult>();
            eventSystem.RaycastAll(pointer, hits);
            if (hits.Count == 0)
            {
                return $"nothing takes a tap at the center of '{target.name}' ({position})";
            }

            RaycastResult hit = hits[0];
            if (hit.gameObject.transform != target.transform && !hit.gameObject.transform.IsChildOf(target.transform))
            {
                return $"'{PathOf(hit.gameObject.transform)}' covers '{target.name}'";
            }

            pointer.pointerCurrentRaycast = hit;
            pointer.pointerPressRaycast = hit;
            pointer.pointerEnter = hit.gameObject;
            ExecuteEvents.ExecuteHierarchy(hit.gameObject, pointer, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(hit.gameObject, pointer, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(hit.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            return null;
        }

        public static string PathOf(Transform transform)
        {
            string path = transform.name;
            for (Transform parent = transform.parent; parent != null; parent = parent.parent)
            {
                path = parent.name + "/" + path;
            }

            return path;
        }

        internal static bool Matches(string path, string target) =>
            path == target || path.EndsWith("/" + target, System.StringComparison.Ordinal);

        private static IEnumerable<GameObject> ActiveObjects()
        {
            var roots = new List<GameObject>();
            for (int index = 0; index < SceneManager.sceneCount; index++)
            {
                Scene scene = SceneManager.GetSceneAt(index);
                if (scene.isLoaded)
                {
                    roots.AddRange(scene.GetRootGameObjects());
                }
            }

            var probe = new GameObject("UnityAutomationProbe");
            Object.DontDestroyOnLoad(probe);
            roots.AddRange(probe.scene.GetRootGameObjects().Where(root => root != probe));
            Object.DestroyImmediate(probe);
            return roots.SelectMany(root => root.GetComponentsInChildren<Transform>(false))
                .Select(transform => transform.gameObject);
        }
    }
}
