using System;

namespace UnityArchitect.Core.Diagnostics
{
    /// <summary>Base of every debug page control: a non-empty label and an optional visibility condition.</summary>
    public abstract class DebugControl
    {
        public string Label { get; }
        public Func<bool> VisibleWhen { get; internal set; }

        protected DebugControl(string label)
        {
            Label = DebugPage.RequireText(label, nameof(label));
        }
    }
}
