using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Core.Diagnostics
{
    public sealed class DebugButton : DebugControl
    {
        private readonly Func<CancellationToken, Task> _action;

        public bool IsDestructive { get; }

        public DebugButton(string label, Func<CancellationToken, Task> action, bool isDestructive = false)
            : base(label)
        {
            _action = action ?? throw new ArgumentNullException(nameof(action));

            IsDestructive = isDestructive;
        }

        public Task ExecuteAsync(CancellationToken cancellationToken = default)
        {
            return _action(cancellationToken) ?? throw new InvalidOperationException($"Debug action '{Label}' returned null.");
        }
    }
}
