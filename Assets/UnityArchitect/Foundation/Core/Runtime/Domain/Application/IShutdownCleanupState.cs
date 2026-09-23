namespace UnityArchitect.Core.Application
{
    /// <summary>
    /// Opt-in ownership state for application shutdown and its handlers.
    /// </summary>
    /// <remarks>
    /// After an attempt completes, true means the owner retains cleanup that a
    /// subsequent ShutdownAsync call can safely continue. It does not authorize
    /// repeating completed work or Dispose. The getter must be thread-safe,
    /// side-effect-free and non-throwing; it must not wait for cleanup to finish.
    /// False does not erase terminal failures.
    /// Owners must not acquire new work after shutdown begins.
    /// </remarks>
    public interface IShutdownCleanupState
    {
        bool HasPendingCleanup { get; }
    }
}
