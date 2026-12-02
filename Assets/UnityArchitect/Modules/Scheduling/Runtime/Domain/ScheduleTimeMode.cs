
namespace UnityArchitect.Systems.Scheduling
{
    public enum ScheduleTimeMode
    {
        /// <summary>
        /// Advances with the Unity time scale.
        /// </summary>
        Scaled,

        /// <summary>
        /// Ignores the Unity time scale but still requires Unity updates.
        /// </summary>
        Unscaled
    }
}
