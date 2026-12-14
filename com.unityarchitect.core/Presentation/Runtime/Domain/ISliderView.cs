using System;

namespace UnityArchitect.Systems.Presentation
{
    /// <summary>
    /// Presents one bounded numeric value without exposing a rendering technology.
    /// Programmatic value writes do not raise <see cref="ValueChanged"/>.
    /// </summary>
    public interface ISliderView
    {
        event Action<float> ValueChanged;

        float Value { get; }

        bool IsInteractable { get; }

        bool IsVisible { get; }

        void SetValue(float value);

        void SetInteractable(bool isInteractable);

        void SetVisible(bool isVisible);
    }
}
