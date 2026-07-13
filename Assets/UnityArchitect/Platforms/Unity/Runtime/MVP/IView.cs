namespace UnityArchitect.Platforms.Unity.MVP
{
    public interface IView
    {
        bool IsVisible { get; }

        void Show();

        void Hide();
    }
}