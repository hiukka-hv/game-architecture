using System.Collections.Generic;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Tutorial
{
    /// <summary>
    /// Lists the renderers that make up a target, so a Shape style lights the target's own outline instead of its
    /// rectangle. A target resolver implements it next to <see cref="ITutorialTargetResolver"/>; a scene
    /// <see cref="TutorialTarget"/> lists its own renderers. Main thread only.
    /// </summary>
    public interface ITutorialHighlightSource
    {
        /// <summary>Adds the target's renderers to the list.</summary>
        /// <returns>False when this source does not know the target.</returns>
        bool TryGetRenderers(string targetId, List<Renderer> renderers);
    }
}
