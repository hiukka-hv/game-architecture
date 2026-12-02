using System;

namespace UnityArchitect.Systems.UINavigation
{
    /// <summary>
    /// Holds a target while it is in use; disposing releases or destroys it per its load policy.
    /// </summary>
    public interface IUINavigationTargetLease : IDisposable
    {
        /// <summary>Gets the leased target.</summary>
        IUINavigationTarget Target { get; }
    }
}
