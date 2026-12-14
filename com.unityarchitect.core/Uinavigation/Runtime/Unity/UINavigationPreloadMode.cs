using UnityEngine;
using UnityEngine.Serialization;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    /// <summary>
    /// How much of a target is prepared ahead of time.
    /// </summary>
    public enum UINavigationPreloadMode
    {
        /// <summary>Nothing is preloaded.</summary>
        None = 0,
        /// <summary>Only the asset is loaded.</summary>
        Asset = 1,
        /// <summary>An instance is created and kept ready.</summary>
        WarmInstance = 2
    }
}
