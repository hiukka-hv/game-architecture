using System;
using UnityEngine;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    /// <summary>
    /// Base class for popups shown by the popup service.
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    public class UnityUINavigationPopup : UnityUINavigationTarget
    {
        [SerializeField]
        private Canvas popupCanvas;

        protected override string AuthoredRoute => string.Empty;

        public sealed override UINavigationLayer Layer =>
            UINavigationLayer.Popup;

        protected override void ValidateTargetConfiguration()
        {
            if (GetSortingCanvas() == null)
            {
                throw new InvalidOperationException(
                    $"Popup navigation target '{name}' requires a Canvas for deterministic sorting.");
            }
        }

        protected override Canvas GetSortingCanvas()
        {
            if (popupCanvas == null)
            {
                popupCanvas = GetComponent<Canvas>();
            }

            return popupCanvas;
        }

        // The root's Canvas drives its RectTransform while the prefab is an asset, so the saved scale and pivot are
        // whatever Unity wrote (often scale 0). Under the popup root the Canvas is nested and those values apply,
        // so the root fills its parent again here, as does the visual root.
        protected override void NormalizeTargetRectTransform()
        {
            var root = transform as RectTransform;
            if (root != null)
            {
                Fill(root);
            }

            if (GetVisualRoot().transform is RectTransform rect && rect != root)
            {
                Fill(rect);
            }
        }

        private static void Fill(RectTransform rect)
        {
            rect.localPosition = Vector3.zero;
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.one;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
        }
    }
}
