namespace UnityArchitect.Platforms.Unity.MVP
{
    /// <summary>
    /// Defines synchronous visibility owned by a presenter. Unity-backed
    /// implementations are called on the Unity main thread and should make
    /// repeated visibility requests safe.
    /// </summary>
    public interface IView :
        IPresenterView
    {
        /// <summary>
        /// Gets whether the view currently owns visible output.
        /// </summary>
        bool IsVisible { get; }

        /// <summary>
        /// Applies the fully visible state.
        /// </summary>
        void Show();

        /// <summary>
        /// Applies the fully hidden, non-interactive state.
        /// </summary>
        void Hide();
    }
}
