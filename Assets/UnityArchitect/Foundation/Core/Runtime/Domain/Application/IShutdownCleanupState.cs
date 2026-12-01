namespace UnityArchitect.Core.Application
{
    /// <summary>
    /// Opt-in ownership state for application shutdown and its handlers.
    /// </summary>
    /// <remarks>
    /// True permits retrying pending cleanup, not repeating completed work or disposing.
    /// An application that has begun shutdown but could not resolve its handlers
    /// still owns pending cleanup until handler initialization succeeds.
    /// The getter must be thread-safe, side-effect-free, non-throwing and non-blocking.
    /// False does not erase terminal failures. Do not acquire new work after shutdown begins.
    /// </remarks>
    public interface IShutdownCleanupState
    {
        bool HasPendingCleanup { get; }
    }
}
