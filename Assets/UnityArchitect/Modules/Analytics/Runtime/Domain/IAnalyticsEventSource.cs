using System;
using System.Collections.ObjectModel;

namespace UnityArchitect.Systems.Analytics
{
    /// <summary>
    /// Raises typed event requests that the service tracks on the caller's behalf.
    /// </summary>
    public interface IAnalyticsEventSource
    {
        /// <summary>Raised when gameplay requests an event.</summary>
        event Action<AnalyticsEventRequest> Requested;
    }
}
