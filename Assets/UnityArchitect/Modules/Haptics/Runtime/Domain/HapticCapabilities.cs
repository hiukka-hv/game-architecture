using System;

namespace UnityArchitect.Systems.Haptics
{
    /// <summary>Feedback features a haptics provider supports on the current device.</summary>
    [Flags]
    public enum HapticCapabilities
    {
        /// <summary>No haptic feedback is available.</summary>
        None = 0,
        /// <summary>Plain vibration is available.</summary>
        Basic = 1 << 0,
        /// <summary>Distinct per-pattern feedback is available.</summary>
        SemanticPatterns = 1 << 1
    }
}
