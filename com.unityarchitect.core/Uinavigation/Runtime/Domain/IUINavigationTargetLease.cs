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

    /// <summary>
    /// A lease whose target has a lifecycle scope (its presenters). The navigator enters the scope after the target is
    /// prepared, so presenters activate with the payload of this presentation; disposing the lease exits it.
    /// </summary>
    public interface IUINavigationScopedTargetLease : IUINavigationTargetLease
    {
        /// <summary>Enters the target scope; repeated calls do nothing.</summary>
        void EnterScope();
    }
}
