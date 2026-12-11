using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Tutorial
{
    /// <summary>
    /// Finds where a step's target is on screen. A game adds one for things that only exist at run time (the item a
    /// player should tap); UI and fixed objects use <see cref="TutorialTarget"/> instead. Main thread only.
    /// </summary>
    public interface ITutorialTargetResolver
    {
        /// <summary>The target's area in screen pixels, or false when this resolver does not know it.</summary>
        bool TryResolve(string targetId, out Rect screenRect);
    }
}
