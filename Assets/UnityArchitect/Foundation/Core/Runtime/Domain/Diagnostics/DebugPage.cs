using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Core.Diagnostics
{
    /// <summary>An immutable debug page: id, display name, controls and an optional action run when the page opens.</summary>
    public sealed class DebugPage
    {
        public string Id { get; }

        public string DisplayName { get; }

        public IReadOnlyList<DebugControl> Controls { get; }
        private readonly Func<CancellationToken, Task> _open;

        public Task OpenAsync(CancellationToken token) => _open?.Invoke(token) ?? Task.CompletedTask;

        public DebugPage(string id, string displayName, IReadOnlyList<DebugControl> controls, Func<CancellationToken, Task> open = null)
        {
            _open = open;
            Id = RequireText(id, nameof(id));
            DisplayName = RequireText(displayName, nameof(displayName));

            if (controls == null)
            {
                throw new ArgumentNullException(nameof(controls));
            }

            DebugControl[] controlSnapshot = new DebugControl[controls.Count];

            for (int index = 0; index < controls.Count; index++)
            {
                controlSnapshot[index] = controls[index]
                    ?? throw new ArgumentException($"Debug control at index {index} is null.", nameof(controls));
            }

            Controls = Array.AsReadOnly(controlSnapshot);
        }

        internal static string RequireText(string value, string parameterName)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("Value cannot be empty.", parameterName);
            }

            return value.Trim();
        }
    }
}
