using System;
using System.Threading;
using System.Threading.Tasks;

namespace Game.GameDebug
{
    /// <summary>
    /// A debug button that floats over the game, outside the Debug popup, for actions QA repeats while playing
    /// (next or previous level). It shows only while <see cref="IsVisible"/> holds.
    /// </summary>
    public sealed class GameDebugShortcut
    {
        private readonly Func<CancellationToken, Task> _action;
        private readonly Func<bool> _visible;

        public GameDebugShortcut(string label, Func<CancellationToken, Task> action, Func<bool> visible = null)
        {
            if (string.IsNullOrWhiteSpace(label))
            {
                throw new ArgumentException("A shortcut needs a label.", nameof(label));
            }

            Label = label;
            _action = action ?? throw new ArgumentNullException(nameof(action));
            _visible = visible;
        }

        public string Label { get; }

        public bool IsVisible => _visible == null || _visible();

        public Task ExecuteAsync(CancellationToken cancellationToken = default) =>
            _action(cancellationToken) ?? throw new InvalidOperationException($"Shortcut '{Label}' returned null.");
    }
}
