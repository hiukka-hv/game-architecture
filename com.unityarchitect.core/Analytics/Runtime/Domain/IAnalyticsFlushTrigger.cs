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

        /// <summary>
        /// True while the app may be suspended or closed before its next frame. An event tracked then is sent
        /// before <c>Track</c> returns instead of on the next frame.
        /// </summary>
        bool IsBackgrounded { get; }
    }
}
