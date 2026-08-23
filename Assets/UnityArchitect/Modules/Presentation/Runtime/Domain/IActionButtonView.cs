using System;

namespace UnityArchitect.Systems.Presentation
{
    public interface IActionButtonView
    {
        event Action Clicked;

        bool IsInteractable { get; }

        bool IsBusy { get; }

        bool IsVisible { get; }

        void SetLabel(string label);

        void SetInteractable(bool isInteractable);

        void SetBusy(bool isBusy);

        void SetVisible(bool isVisible);
    }
}
