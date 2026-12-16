using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Tutorial
{
    /// <summary>Where the bubble goes.</summary>
    public enum TutorialBubblePlacement
    {
        /// <summary>Beside the target, its tail pointing at it.</summary>
        NearTarget,

        /// <summary>At a fixed place on screen, set by the style's anchor.</summary>
        Anchored,
    }

    /// <summary>What the shade leaves lit around a target.</summary>
    public enum TutorialHighlight
    {
        /// <summary>A rectangle around the target, spacing included.</summary>
        Rect,
        /// <summary>The target's own outline, from its renderers; a rectangle when it has none.</summary>
        Shape,
    }

    /// <summary>
    /// One look of the overlay, chosen by a step's style name: shade, bubble placement and which parts show. Data
    /// only; new looks are new entries in the overlay prefab.
    /// </summary>
    [Serializable]
    public sealed class TutorialStyle
    {
        public string name;
        [Tooltip("Darkness around the target; 0 shows no shade.")]
        [Range(0f, 1f)] public float shade;
        [Tooltip("Rect lights a rectangle around the target; Shape lights only the target's outline, from the " +
                 "renderers its resolver or TutorialTarget lists, and falls back to Rect without them.")]
        public TutorialHighlight highlight = TutorialHighlight.Rect;
        [Tooltip("Shape only: how far the lit outline grows past the target, in screen pixels.")]
        [Min(0f)] public float shapeSpread = 12f;
        [Tooltip("Shape only: how soft the lit outline's edge is; low is sharp.")]
        [Range(0.01f, 1f)] public float shapeSoftness = 0.5f;
        public TutorialBubblePlacement placement = TutorialBubblePlacement.NearTarget;
        [Tooltip("Bubble centre for Anchored, as a fraction of the screen.")]
        public Vector2 anchor = new Vector2(0.5f, 0.55f);
        public bool showMascot;
        public bool showHand;
        [Tooltip("Shows the tap-to-continue line when the step finishes on a tap anywhere.")]
        public bool showContinue = true;
    }
}
