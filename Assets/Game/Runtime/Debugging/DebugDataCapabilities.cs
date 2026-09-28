using System;

namespace Game.Debugging
{
    [Flags]
    internal enum DebugDataCapabilities
    {
        ReadOnly = 0,
        Apply = 1,
        Save = 2
    }
}
