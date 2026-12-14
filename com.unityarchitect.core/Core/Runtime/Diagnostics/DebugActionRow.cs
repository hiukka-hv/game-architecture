using System;
using System.Collections.Generic;

namespace UnityArchitect.Core.Diagnostics
{
    /// <summary>A labelled row of buttons shown side by side on a debug page.</summary>
    public sealed class DebugActionRow : DebugControl
    {
        public IReadOnlyList<DebugButton> Buttons { get; }

        public DebugActionRow(string label, params DebugButton[] buttons) : base(label)
        {
            if (buttons == null || buttons.Length == 0)
            {
                throw new ArgumentException("An action row needs buttons.", nameof(buttons));
            }

            DebugButton[] copy = (DebugButton[])buttons.Clone();
            foreach (DebugButton button in copy)
            {
                if (button == null)
                {
                    throw new ArgumentException("An action row cannot contain null.", nameof(buttons));
                }
            }

            Buttons = Array.AsReadOnly(copy);
        }
    }
}
