using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Core.Diagnostics
{
    /// <summary>Lets the user pick one of a list of options; the selection can be applied synchronously or asynchronously.</summary>
    public sealed class DebugChoice : DebugControl
    {
        public Func<IReadOnlyList<string>> Options { get; }
        public Func<int> Selected { get; }
        public Action<int> Select { get; }
        public Func<int, CancellationToken, Task> SelectAsync { get; }
        public Func<int, DebugSeverity> Severity { get; }

        public DebugChoice(string label, Func<IReadOnlyList<string>> options,
            Func<int> selected, Action<int> select,
            Func<int, CancellationToken, Task> selectAsync = null,
            Func<int, DebugSeverity> severity = null) : base(label)
        {
            Options = options ?? throw new ArgumentNullException(nameof(options));
            Selected = selected ?? throw new ArgumentNullException(nameof(selected));
            Select = select ?? throw new ArgumentNullException(nameof(select));
            SelectAsync = selectAsync ?? ((index, token) =>
            {
                token.ThrowIfCancellationRequested();
                Select(index);
                return Task.CompletedTask;
            });
            Severity = severity;
        }
    }
}
