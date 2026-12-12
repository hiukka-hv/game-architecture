using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.GameDebug
{
    /// <summary>
    /// The floating debug buttons of the scenes open right now. It lives in the Persistent scope; each scene adds
    /// its shortcuts when it opens and takes them back when it closes
    /// (see <see cref="GameDebugServiceCollectionExtensions.AddGameDebugShortcut"/>).
    /// </summary>
    public sealed class GameDebugShortcuts
    {
        private readonly List<GameDebugShortcut> _shortcuts = new List<GameDebugShortcut>();

        /// <summary>Changes each time shortcuts are added or taken back.</summary>
        public int Version { get; private set; }

        public IReadOnlyList<GameDebugShortcut> Current => _shortcuts.ToList();

        public IDisposable Add(IEnumerable<GameDebugShortcut> shortcuts)
        {
            List<GameDebugShortcut> added = (shortcuts ?? throw new ArgumentNullException(nameof(shortcuts)))
                .Where(shortcut => shortcut != null).ToList();
            _shortcuts.AddRange(added);
            Version++;
            return new Registration(this, added);
        }

        private sealed class Registration : IDisposable
        {
            private GameDebugShortcuts _owner;
            private readonly List<GameDebugShortcut> _added;

            public Registration(GameDebugShortcuts owner, List<GameDebugShortcut> added)
            {
                _owner = owner;
                _added = added;
            }

            public void Dispose()
            {
                if (_owner == null)
                {
                    return;
                }

                _owner._shortcuts.RemoveAll(_added.Contains);
                _owner.Version++;
                _owner = null;
            }
        }
    }
}
