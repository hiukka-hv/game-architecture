using System;

namespace UnityArchitect.Systems.Advertising
{
    /// <summary>
    /// An access policy that can change over time and notifies listeners.
    /// </summary>
    public interface IAdvertisingAccessPolicyChangeSource
    {
        /// <summary>Raised when decisions may differ from earlier ones.</summary>
        event Action Changed;
    }
}
