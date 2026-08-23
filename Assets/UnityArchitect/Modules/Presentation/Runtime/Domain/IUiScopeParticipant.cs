using UnityArchitect.Core.Lifecycle;

namespace UnityArchitect.Systems.Presentation
{
    /// <summary>
    /// Participates in one UI scope without requiring manual registration.
    /// Lower order values initialize and enter before higher values. Participants
    /// with the same order must remain independent from one another.
    /// </summary>
    public interface IUiScopeParticipant : IScopeLifecycleParticipant
    {
        int Order { get; }
    }
}
