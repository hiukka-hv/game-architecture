using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Core.Diagnostics
{
    /// <summary>Shows and changes a boolean; the change is applied asynchronously.</summary>
    public sealed class DebugToggle : DebugControl
    {
        private readonly Func<bool> _getValue;
        private readonly Func<bool, CancellationToken, Task> _setValue;

        public DebugToggle(string label, Func<bool> getValue, Func<bool, CancellationToken, Task> setValue)
            : base(label)
        {
            _getValue = getValue ?? throw new ArgumentNullException(nameof(getValue));

            _setValue = setValue ?? throw new ArgumentNullException(nameof(setValue));
        }

        public bool GetValue() => _getValue();

        public Task SetValueAsync(bool value, CancellationToken cancellationToken = default)
        {
            return _setValue(value, cancellationToken) ?? throw new InvalidOperationException($"Debug toggle '{Label}' returned null.");
        }
    }
}
