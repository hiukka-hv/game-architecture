using System;

namespace UnityArchitect.Systems.Analytics
{
    /// <summary>
    /// Requests a best-effort analytics flush without coupling the domain
    /// service to a platform lifecycle implementation.
    /// </summary>
    public interface IAnalyticsFlushTrigger
    {
        event Action FlushRequested;
    }
}
