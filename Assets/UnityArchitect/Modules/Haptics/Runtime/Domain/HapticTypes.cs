using System;

namespace UnityArchitect.Systems.Haptics
{
    public enum HapticPattern
    {
        Selection = 0,
        Light = 1,
        Medium = 2,
        Heavy = 3,
        Success = 4,
        Warning = 5,
        Error = 6
    }

    [Flags]
    public enum HapticCapabilities
    {
        None = 0,
        Basic = 1 << 0,
        SemanticPatterns = 1 << 1
    }

    public enum HapticPlayResult
    {
        Played = 0,
        Disabled = 1,
        Unsupported = 2,
        RateLimited = 3,
        WrongThread = 4,
        Failed = 5
    }
}
