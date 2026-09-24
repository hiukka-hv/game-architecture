using System;
using System.Collections.Generic;

namespace UnityArchitect.Core.Diagnostics
{
    public sealed class DebugChoice : DebugControl
    {
        public Func<IReadOnlyList<string>> Options { get; }
        public Func<int> Selected { get; }
        public Action<int> Select { get; }

        public DebugChoice(string label, Func<IReadOnlyList<string>> options,
            Func<int> selected, Action<int> select) : base(label)
        {
            Options = options ?? throw new ArgumentNullException(nameof(options));
            Selected = selected ?? throw new ArgumentNullException(nameof(selected));
            Select = select ?? throw new ArgumentNullException(nameof(select));
        }
    }
}
