using System;
using UnityEngine;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.Transition
{
    /// <summary>
    /// Blocks input while a transition runs.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnityTransitionInputBlocker :
        MonoBehaviour
    {
        private const float MinimumScale = 0.0001f;

        [SerializeField]
        private CanvasGroup canvasGroup;

        public CanvasGroup CanvasGroup =>
            canvasGroup;

        public bool IsBlocking =>
            canvasGroup != null &&
            canvasGroup.interactable &&
            canvasGroup.blocksRaycasts;

        public void Validate()
        {
            if (canvasGroup == null)
            {
                throw new InvalidOperationException("Transition Input Blocker requires a CanvasGroup.");
            }

            if (canvasGroup.transform != transform && !canvasGroup.transform.IsChildOf(transform))
            {
                throw new InvalidOperationException("Transition Input Blocker CanvasGroup must belong to its hierarchy.");
            }

            Canvas canvas = canvasGroup.GetComponentInParent<Canvas>();
            ValidateCanvas(canvas);
            ValidateCanvasScale(canvas.transform.lossyScale);
            ValidateRaycaster(canvas);
            ValidateHasRaycastTarget();
        }

        private static void ValidateCanvas(Canvas canvas)
        {
            if (canvas == null || !canvas.enabled || !canvas.gameObject.activeInHierarchy)
            {
                throw new InvalidOperationException("Transition Input Blocker must belong to an active, enabled Canvas.");
            }
        }

        private static void ValidateRaycaster(Canvas canvas)
        {
            GraphicRaycaster raycaster = canvas.GetComponent<GraphicRaycaster>();

            if (raycaster == null || !raycaster.enabled || !raycaster.gameObject.activeInHierarchy)
            {
                throw new InvalidOperationException(
                    "Transition Canvas requires an active, enabled GraphicRaycaster so a covered transition " +
                    "can block input.");
            }
        }

        private void ValidateHasRaycastTarget()
        {
            Graphic[] graphics = canvasGroup.GetComponentsInChildren<Graphic>(true);

            for (int index = 0; index < graphics.Length; index++)
            {
                Graphic graphic = graphics[index];

                if (graphic != null &&
                    graphic.enabled &&
                    graphic.gameObject.activeInHierarchy &&
                    graphic.raycastTarget)
                {
                    return;
                }
            }

            throw new InvalidOperationException(
                "Transition Input Blocker requires at least one active, enabled UI Graphic with Raycast Target " +
                "enabled.");
        }

        internal void SetBlocked(bool blocked)
        {
            canvasGroup.interactable = blocked;
            canvasGroup.blocksRaycasts = blocked;
        }

        private static void ValidateCanvasScale(Vector3 scale)
        {
            if (!IsFinite(scale.x) ||
                !IsFinite(scale.y) ||
                Mathf.Abs(scale.x) < MinimumScale ||
                Mathf.Abs(scale.y) < MinimumScale)
            {
                throw new InvalidOperationException(
                    "Transition Canvas must have a finite, non-zero " +
                    "effective X/Y scale.");
            }
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) &&
                   !float.IsInfinity(value);
        }
    }
}
