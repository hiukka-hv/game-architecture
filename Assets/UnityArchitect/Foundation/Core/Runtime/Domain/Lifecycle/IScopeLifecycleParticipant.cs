using System;

namespace UnityArchitect.Core.Lifecycle
{
    /// <summary>
    /// Participates in the ordered lifecycle of a service-provider scope.
    /// Implementations must make disposal safe before, during, and after
    /// initialization, including after initialization throws. Exit and disposal
    /// must also remain safe to repeat.
    /// </summary>
    public interface IScopeLifecycleParticipant : IDisposable
    {
        /// <summary>
        /// Resolves owned collaborators and prepares the participant. If this
        /// method throws after acquiring ownership, the containing scope calls
        /// <see cref="IDisposable.Dispose"/> on this participant.
        /// </summary>
        void Initialize(IServiceProvider serviceProvider);

        void Enter();

        void Exit();
    }
}
