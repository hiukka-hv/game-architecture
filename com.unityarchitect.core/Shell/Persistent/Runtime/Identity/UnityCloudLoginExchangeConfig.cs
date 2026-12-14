using UnityEngine;

namespace Game.Persistent
{
    /// <summary>Cloud-owned additive exchange configuration, independent of reusable login acquisition.</summary>
    public abstract class UnityCloudLoginExchangeConfig : ScriptableObject
    {
        /// <summary>
        /// Validate and capture metadata and delegate inputs without creating providers or calling SDK services.
        /// The returned registration must remain usable independently of later asset edits.
        /// </summary>
        public abstract UnityCloudLoginExchangeRegistration Capture();
    }
}
