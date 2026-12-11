using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.GameDebug
{
    /// <summary>
    /// The debug sections of the scenes open right now. It lives in the Persistent scope next to the Debug popup;
    /// each scene adds its own sections when it opens and takes them back when it closes
    /// (see <see cref="GameDebugServiceCollectionExtensions.AddGameDebugSection"/>).
    /// </summary>
    public sealed class GameDebugSceneSections
    {
        private readonly List<IGameDebugSection> _sections = new List<IGameDebugSection>();

        public IReadOnlyList<IGameDebugSection> Current => _sections.ToList();

        public IDisposable Add(IEnumerable<IGameDebugSection> sections)
        {
            List<IGameDebugSection> added = (sections ?? throw new ArgumentNullException(nameof(sections)))
                .Where(section => section != null).ToList();
            _sections.AddRange(added);
            return new Registration(this, added);
        }

        private sealed class Registration : IDisposable
        {
            private GameDebugSceneSections _owner;
            private readonly List<IGameDebugSection> _added;

            public Registration(GameDebugSceneSections owner, List<IGameDebugSection> added)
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

                foreach (IGameDebugSection section in _added)
                {
                    _owner._sections.Remove(section);
                }

                _owner = null;
            }
        }
    }
}
