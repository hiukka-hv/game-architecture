
namespace UnityArchitect.Systems.UINavigation
{
    /// <summary>
    /// Layer a navigation target belongs to.
    /// </summary>
    public enum UINavigationLayer
    {
        /// <summary>Full screens with a back stack.</summary>
        Screen = 0,
        /// <summary>Popups shown over the current screen.</summary>
        Popup = 1
    }
}
