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

        protected override void NormalizeTargetRectTransform()
        {
            if (!(GetVisualRoot().transform is RectTransform rect))
            {
                return;
            }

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
