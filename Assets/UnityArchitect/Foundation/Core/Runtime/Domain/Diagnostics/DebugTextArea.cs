using System;

namespace UnityArchitect.Core.Diagnostics
{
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
