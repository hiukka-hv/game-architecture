using UnityEngine;
using UnityEngine.Serialization;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    /// <summary>
    /// What happens to a target after it is dismissed.
    /// </summary>
    public enum UINavigationLoadPolicy
    {
        /// <summary>The instance is released when the target is dismissed.</summary>
        ReleaseOnDismiss = 0,
        /// <summary>The instance stays loaded for reuse.</summary>
        KeepAlive = 1
    }
}
