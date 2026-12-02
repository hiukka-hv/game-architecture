using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Presentation
{
    /// <summary>
    /// A view that lets the user pick one option from a list.
    /// </summary>
    public interface IOptionSelectorView
    {
        /// <summary>Raised when the user picks another option.</summary>
        event Action<int> SelectedIndexChanged;

        int SelectedIndex { get; }

        bool IsInteractable { get; }

        bool IsVisible { get; }

        /// <summary>Replaces the options shown.</summary>
        void SetOptions(IReadOnlyList<string> options);

        /// <summary>Selects an option without treating it as a user choice.</summary>
        void SetSelectedIndex(int index);

        void SetInteractable(bool isInteractable);

        void SetVisible(bool isVisible);
    }
}
