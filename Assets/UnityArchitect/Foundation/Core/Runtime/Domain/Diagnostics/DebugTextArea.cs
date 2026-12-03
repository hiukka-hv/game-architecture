using System;

namespace UnityArchitect.Core.Diagnostics
{
    /// <summary>Read-only multi-line text, read again each time the page draws.</summary>
    public sealed class DebugTextArea : DebugControl
    {
        public Func<string> Read { get; }
        public bool Expand { get; }

        public DebugTextArea(string label, Func<string> read, bool expand = false) : base(label)
        {
            Read = read ?? throw new ArgumentNullException(nameof(read));
            Expand = expand;
        }
    }
}
