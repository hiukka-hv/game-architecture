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
        public TutorialBubblePlacement placement = TutorialBubblePlacement.NearTarget;
        [Tooltip("Bubble centre for Anchored, as a fraction of the screen.")]
        public Vector2 anchor = new Vector2(0.5f, 0.55f);
        public bool showMascot;
        public bool showHand;
        [Tooltip("Shows the tap-to-continue line when the step finishes on a tap anywhere.")]
        public bool showContinue = true;
    }
}
