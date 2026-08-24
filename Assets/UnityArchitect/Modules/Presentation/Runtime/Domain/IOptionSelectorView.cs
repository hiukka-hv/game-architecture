using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Presentation
{
    public interface IOptionSelectorView
    {
        event Action<int> SelectedIndexChanged;

        int SelectedIndex { get; }

        bool IsInteractable { get; }

        bool IsVisible { get; }

        void SetOptions(IReadOnlyList<string> options);

        void SetSelectedIndex(int index);

        void SetInteractable(bool isInteractable);

        void SetVisible(bool isVisible);
    }
}
