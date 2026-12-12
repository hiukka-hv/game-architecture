using System;
using System.Collections.Generic;
using System.Linq;
using UnityArchitect.Core.Diagnostics;

namespace Game.GameDebug
{
    /// <summary>Every registered debug section of the current scope, in order.</summary>
    public sealed class GameDebugSections
    {
        private readonly IReadOnlyList<IGameDebugSection> _sections;

        public GameDebugSections(IEnumerable<IGameDebugSection> sections)
        {
            _sections = (sections ?? throw new ArgumentNullException(nameof(sections)))
                .Where(section => section != null).OrderBy(section => section.Order).ToList();
        }

        public int Count => _sections.Count;

        public IReadOnlyList<DebugPage> CreatePages() => _sections.Select(section => section.CreatePage()).ToList();
    }
}
