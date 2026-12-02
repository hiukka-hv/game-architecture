
namespace UnityArchitect.Systems.UINavigation
{
    /// <summary>
    /// How a new popup relates to popups already shown.
    /// </summary>
    public enum UIPopupPresentationMode
    {
        /// <summary>Shows on top of the current popup.</summary>
        Stack = 0,
        /// <summary>Replaces the top popup.</summary>
        ReplaceCurrent = 1,
        /// <summary>Dismisses all popups, then shows this one.</summary>
        DismissAll = 2,
        /// <summary>Waits until the current popup closes.</summary>
        Enqueue = 3
    }
}
