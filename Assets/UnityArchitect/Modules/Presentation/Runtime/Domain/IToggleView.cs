using System;

namespace UnityArchitect.Systems.Presentation
{
    /// <summary>
    /// Presents one boolean selection without exposing a rendering technology.
    /// Programmatic state writes do not raise <see cref="ValueChanged"/>.
    /// </summary>
    public interface IToggleView
    {
        event Action<bool> ValueChanged;

        bool IsOn { get; }

        bool IsInteractable { get; }

        bool IsVisible { get; }

        void SetIsOn(bool isOn);

        void SetInteractable(bool isInteractable);

        void SetVisible(bool isVisible);
    }
}
