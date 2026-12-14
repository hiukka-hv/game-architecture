
namespace UnityArchitect.Systems.Scheduling
{
    public enum ScheduledCallbackFailurePolicy
    {
        /// <summary>
        /// Cancels a repeating task after its callback throws.
        /// </summary>
        CancelTask,

        /// <summary>
        /// Keeps a repeating task active after its callback throws.
        /// </summary>
        Continue
    }
}
