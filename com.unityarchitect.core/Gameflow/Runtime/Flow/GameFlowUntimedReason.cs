namespace UnityArchitect.GameFlow
{
    /// <summary>Why a step may run without a timeout.</summary>
    /// <remarks>
    /// The application flow standard requires every wait on IO, a provider or the
    /// network to be bounded by a timeout or to record why it is not. The pipeline
    /// inspector warns about a step whose timeout is zero and whose reason is
    /// <see cref="None"/>. The value is documentation only and does not change
    /// runtime behavior.
    /// </remarks>
    public enum GameFlowUntimedReason
    {
        None = 0,
        CompletesImmediately = 1,
        LocalOperation = 2,
        WaitsForPlayer = 3,
        BoundedInternally = 4
    }
}
