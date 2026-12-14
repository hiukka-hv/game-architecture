namespace UnityArchitect.Systems.Haptics
{
    /// <summary>Outcome of a haptic play request.</summary>
    public enum HapticPlayResult
    {
        /// <summary>The feedback was triggered.</summary>
        Played = 0,
        /// <summary>Haptics are turned off.</summary>
        Disabled = 1,
        /// <summary>The device or provider cannot play the pattern.</summary>
        Unsupported = 2,
        /// <summary>The request was dropped by the minimum-interval limiter.</summary>
        RateLimited = 3,
        /// <summary>The request came from a non-main thread.</summary>
        WrongThread = 4,
        /// <summary>The provider threw while playing.</summary>
        Failed = 5
    }
}
