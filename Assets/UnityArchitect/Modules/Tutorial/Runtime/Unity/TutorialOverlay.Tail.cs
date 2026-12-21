using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Tutorial
{
    // Separate tail: a part of its own that slides along the bubble's edge to the target, so it points at targets the
    // bubble itself cannot reach before the screen edge stops it. Without the part the tail stays drawn in the frame.
    public sealed partial class TutorialOverlay
    {
        [Header("Separate tail")]
        [Tooltip("Optional tail, a child of the bubble drawn pointing down with its pivot at the middle of its top. It " +
            "slides to the target and turns over when the bubble sits below it; the frame then never flips and needs " +
            "a sprite without a tail. Empty keeps the tail drawn in the frame.")]
        [SerializeField] private RectTransform bubbleTail;
        [Tooltip("How far the tail's top reaches inside the bubble's bottom edge, in canvas units.")]
        [SerializeField, Min(0f)] private float tailInsetBottom = 24f;
        [Tooltip("The same at the bubble's top edge, when the tail points up.")]
        [SerializeField, Min(0f)] private float tailInsetTop = 24f;
        [Tooltip("Closest the tail's middle comes to the bubble's left and right edges, clear of its round corners.")]
        [SerializeField, Min(0f)] private float tailMargin = 80f;

        // How far the tail sticks out of the bubble on the side it points to.
        private float TailLength(bool pointsUp) => bubbleTail == null ? 0f
            : Mathf.Max(0f, bubbleTail.rect.height - (pointsUp ? tailInsetTop : tailInsetBottom));

        // The hand reaches below its target, so a bubble with a separate tail stays above it wherever there is room.
        private bool FitsAboveHand(Rect area, Rect focus, float height) => bubbleTail != null && _style.showHand
            && focus.yMax + spacing + TailLength(false) + height <= area.yMax;

        private void LayoutTail(Vector2 bubblePosition, Vector2 size, float? targetX, bool pointsUp)
        {
            // Without a target the tail points to the mascot, who is talking.
            float? towards = targetX ?? (_style.showMascot ? bubblePosition.x + mascotOffset.x : (float?)null);
            float x = towards.HasValue
                ? TailOffset(towards.Value, bubblePosition.x, size.x, tailMargin)
                : (tailX - 0.5f) * size.x;
            float y = pointsUp ? size.y * 0.5f - tailInsetTop : tailInsetBottom - size.y * 0.5f;
            bubbleTail.localPosition = new Vector3(x, y, 0f) + (Vector3)bubble.rect.center;
            bubbleTail.localScale = new Vector3(1f, pointsUp ? -1f : 1f, 1f);
        }

        // Moves the mascot to the other side of the bubble when it would cover the tail or target or leave the screen.
        private Vector2 MascotSide(Vector2 position, Rect area, Rect focus)
        {
            Vector2 size = Vector2.Scale(mascot.rect.size, mascot.localScale);
            Vector2 tail = bubbleTail.rect.size;
            Vector2 root = bubble.anchoredPosition + (Vector2)bubbleTail.localPosition;
            float middle = root.y - tail.y * 0.5f * Mathf.Sign(bubbleTail.localScale.y);
            var tailRect = new Rect(root.x - tail.x * 0.5f, middle - tail.y * 0.5f, tail.x, tail.y);
            return ClearSide(position, bubble.anchoredPosition.x, size, area, tailRect, focus);
        }

        /// <summary>
        /// Where the tail's middle sits against the bubble's centre so it is under <paramref name="targetX"/>, kept
        /// <paramref name="margin"/> inside the bubble's sides.
        /// </summary>
        public static float TailOffset(float targetX, float bubbleX, float width, float margin)
        {
            float reach = Mathf.Max(0f, width * 0.5f - margin);
            return Mathf.Clamp(targetX - bubbleX, -reach, reach);
        }

        /// <summary>
        /// The mascot's position, or its mirror across the bubble's centre when only the mirror stays on screen and
        /// off the tail and target.
        /// </summary>
        public static Vector2 ClearSide(Vector2 position, float bubbleX, Vector2 size, Rect area, Rect tail,
            Rect target)
        {
            var mirrored = new Vector2(2f * bubbleX - position.x, position.y);
            return !IsClear(position) && IsClear(mirrored) ? mirrored : position;

            bool IsClear(Vector2 centre)
            {
                var rect = new Rect(centre - size * 0.5f, size);
                return rect.xMin >= area.xMin && rect.xMax <= area.xMax && !rect.Overlaps(tail)
                    && !rect.Overlaps(target);
            }
        }
    }
}
