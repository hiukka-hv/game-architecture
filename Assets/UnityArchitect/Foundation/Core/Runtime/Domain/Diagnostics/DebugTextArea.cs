using System;

namespace UnityArchitect.Core.Diagnostics
{
    public sealed class DebugTextArea : DebugControl
    {
        public Func<string> Read { get; }

        public DebugTextArea(string label, Func<string> read) : base(label)
        {
            Read = read ?? throw new ArgumentNullException(nameof(read));
        }
    }
}
