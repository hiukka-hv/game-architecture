using System;

namespace UnityArchitect.Core.Diagnostics
{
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
