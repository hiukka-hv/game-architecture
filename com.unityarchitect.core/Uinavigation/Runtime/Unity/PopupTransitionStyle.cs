namespace UnityArchitect.Platforms.Unity.UINavigation
{
    /// <summary>How a popup appears and leaves.</summary>
    public enum PopupTransitionStyle
    {
        /// <summary>The whole popup fades in and out.</summary>
        Fade = 0,

        /// <summary>The backdrop fades while the panel grows past its size and settles, then shrinks away.</summary>
        Pop = 1
    }
}
