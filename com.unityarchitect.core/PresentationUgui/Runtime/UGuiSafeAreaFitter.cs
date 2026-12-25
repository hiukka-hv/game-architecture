using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation
{
    /// <summary>
    /// Keeps a RectTransform inside the device safe area.
    /// </summary>
    [AddComponentMenu("Unity Architect/Presentation/Safe Area Fitter")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class UGuiSafeAreaFitter : MonoBehaviour
    {
        [SerializeField]
        private RectTransform target;

        [SerializeField]
        private bool applyHorizontal = true;

        [SerializeField]
        private bool applyVertical = true;

        private Rect _lastSafeArea;
        private Vector2 _lastScreenSize;
        private bool _hasSnapshot;

        public RectTransform Target => target;

        public bool ApplyHorizontal => applyHorizontal;

        public bool ApplyVertical => applyVertical;

        public bool Refresh()
        {
            return Refresh(Screen.safeArea, new Vector2(Screen.width, Screen.height));
        }

        internal bool Refresh(Rect safeArea, Vector2 screenSize)
        {
            // Unity reports an empty screen for a frame while the Game view or window changes size.
            return screenSize.x > 0f && screenSize.y > 0f && Apply(safeArea, screenSize);
        }

        public bool Apply(Rect safeArea, Vector2 screenSize)
        {
            EnsureTarget();

            if (_hasSnapshot &&
                _lastSafeArea == safeArea &&
                _lastScreenSize == screenSize)
            {
                return false;
            }

            Rect anchors = UGuiSafeAreaUtility.CalculateNormalizedAnchors(safeArea, screenSize);
            Vector2 anchorMin = target.anchorMin;
            Vector2 anchorMax = target.anchorMax;

            if (applyHorizontal)
            {
                anchorMin.x = anchors.xMin;
                anchorMax.x = anchors.xMax;
            }

            if (applyVertical)
            {
                anchorMin.y = anchors.yMin;
                anchorMax.y = anchors.yMax;
            }

            bool changed =
                target.anchorMin != anchorMin ||
                target.anchorMax != anchorMax;
            if (changed)
            {
                target.anchorMin = anchorMin;
                target.anchorMax = anchorMax;
            }

            _lastSafeArea = safeArea;
            _lastScreenSize = screenSize;
            _hasSnapshot = true;
            return changed;
        }

        private void Reset()
        {
            target = GetComponent<RectTransform>();
            _hasSnapshot = false;
        }

        private void OnEnable()
        {
            _hasSnapshot = false;
            Refresh();
        }

        private void OnValidate()
        {
            EnsureTarget();
            _hasSnapshot = false;
        }

        private void Update()
        {
            Refresh();
        }

        private void EnsureTarget()
        {
            if (target == null)
            {
                target = GetComponent<RectTransform>();
            }

            if (target == null)
            {
                throw new InvalidOperationException(
                    $"Safe-area fitter '{name}' requires a RectTransform.");
            }
        }
    }
}
