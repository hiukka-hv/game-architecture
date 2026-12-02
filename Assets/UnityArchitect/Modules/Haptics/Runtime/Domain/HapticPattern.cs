namespace UnityArchitect.Systems.Haptics
{
    /// <summary>Semantic haptic feedback patterns a provider maps to platform-specific effects.</summary>
    public enum HapticPattern
    {
        /// <summary>Subtle tick for moving through a selection.</summary>
        Selection = 0,
        /// <summary>Light impact.</summary>
        Light = 1,
        /// <summary>Medium impact.</summary>
        Medium = 2,
        /// <summary>Heavy impact.</summary>
        Heavy = 3,
        /// <summary>Positive outcome notification.</summary>
        Success = 4,
        /// <summary>Cautionary notification.</summary>
        Warning = 5,
        /// <summary>Negative outcome notification.</summary>
        Error = 6
    }
}
