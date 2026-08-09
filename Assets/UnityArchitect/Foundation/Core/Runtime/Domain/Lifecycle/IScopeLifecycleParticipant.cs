using System;

namespace UnityArchitect.Core.Lifecycle
{
    /// <summary>
    /// Participates in the ordered lifecycle of a service-provider scope.
    /// Implementations must make exit and disposal safe to repeat.
    /// </summary>
    public interface IScopeLifecycleParticipant : IDisposable
    {
        void Initialize(IServiceProvider serviceProvider);

        void Enter();

        void Exit();
    }
}
