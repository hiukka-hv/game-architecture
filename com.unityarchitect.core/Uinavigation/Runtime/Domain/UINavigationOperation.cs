
namespace UnityArchitect.Systems.UINavigation
{
    /// <summary>
    /// Kind of navigation step passed to targets.
    /// </summary>
    public enum UINavigationOperation
    {
        /// <summary>The first target at startup.</summary>
        Initial = 0,
        /// <summary>A screen was pushed.</summary>
        Push = 1,
        /// <summary>A screen replaced the current one.</summary>
        Replace = 2,
        /// <summary>A screen was popped.</summary>
        Pop = 3,
        /// <summary>A popup was presented.</summary>
        Present = 4,
        /// <summary>A popup was dismissed.</summary>
        Dismiss = 5,
        /// <summary>The target was covered.</summary>
        Pause = 6,
        /// <summary>The target was uncovered.</summary>
        Resume = 7
    }
}
