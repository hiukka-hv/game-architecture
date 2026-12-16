using System.Collections.Generic;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Tutorial
{
    /// <summary>
    /// Names a UI element or scene object as a tutorial target, so a step can point at it without code. Its area is
    /// the RectTransform, else the Renderer or Collider bounds seen by the main camera. Main thread only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TutorialTarget : MonoBehaviour
    {
        private static readonly List<TutorialTarget> Active = new List<TutorialTarget>();

        [SerializeField] private string targetId;

        public string TargetId => targetId;

        /// <summary>The enabled target with this id, or null.</summary>
        public static TutorialTarget Find(string id)
        {
            foreach (TutorialTarget target in Active)
            {
                if (target.targetId == id)
                {
                    return target;
                }
            }

            return null;
        }

        public bool TryGetScreenRect(out Rect screenRect)
        {
            if (transform is RectTransform rect)
            {
                Canvas canvas = GetComponentInParent<Canvas>();
                Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                    ? canvas.worldCamera : null;
                var corners = new Vector3[4];
                rect.GetWorldCorners(corners);
                screenRect = TutorialScreen.Enclose(corners, camera, camera == null);
                return true;
            }

            Bounds? bounds = TryGetComponent(out Renderer renderer) ? renderer.bounds
                : TryGetComponent(out Collider body) ? body.bounds
                : TryGetComponent(out Collider2D flat) ? flat.bounds : (Bounds?)null;
            if (bounds == null || Camera.main == null)
            {
                screenRect = default;
                return false;
            }

            screenRect = TutorialScreen.Enclose(bounds.Value, Camera.main);
            return true;
        }

        /// <summary>
        /// Fills the list with this object's renderers, children included, for a Shape highlight; UI targets have none.
        /// </summary>
        public void GetRenderers(List<Renderer> renderers)
        {
            if (!(transform is RectTransform))
            {
                GetComponentsInChildren(false, renderers);
            }
        }

        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);
    }

    /// <summary>Screen-space helpers for targets.</summary>
    public static class TutorialScreen
    {
        /// <summary>The screen rectangle around world bounds seen by a camera.</summary>
        public static Rect Enclose(Bounds bounds, Camera camera)
        {
            Vector3 min = bounds.min;
            Vector3 max = bounds.max;
            var corners = new[]
            {
                new Vector3(min.x, min.y, min.z), new Vector3(max.x, max.y, max.z),
                new Vector3(min.x, max.y, min.z), new Vector3(max.x, min.y, max.z),
            };
            return Enclose(corners, camera, false);
        }

        /// <summary>The screen rectangle around world points; overlay canvases already use screen space.</summary>
        public static Rect Enclose(Vector3[] corners, Camera camera, bool alreadyScreen)
        {
            Vector2 lo = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 hi = new Vector2(float.MinValue, float.MinValue);
            foreach (Vector3 corner in corners)
            {
                Vector2 p = alreadyScreen ? (Vector2)corner : (Vector2)camera.WorldToScreenPoint(corner);
                lo = Vector2.Min(lo, p);
                hi = Vector2.Max(hi, p);
            }

            return Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
        }
    }
}
