using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Analytics
{
    /// <summary>
    /// Supplies user property values and reports changes to them.
    /// </summary>
    public interface IAnalyticsUserPropertySource
    {
        /// <summary>Gets the current value of every user property.</summary>
        IReadOnlyList<AnalyticsUserProperty> Current { get; }

        /// <summary>Raised when one property changes.</summary>
        event Action<AnalyticsUserProperty> Changed;

        /// <summary>Raised when reading a property fails.</summary>
        event Action<Exception> Failed;
    }
}
