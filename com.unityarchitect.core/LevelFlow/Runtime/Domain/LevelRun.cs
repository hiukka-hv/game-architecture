using System;

namespace UnityArchitect.Systems.LevelFlow
{
    /// <summary>Immutable identity for one attempt, retained across revival.</summary>
    public sealed class LevelRun
    {
        internal LevelRun(LevelSelection selection)
        {
            Id = Guid.NewGuid();
            Selection = selection;
        }

        public Guid Id { get; }
        public LevelSelection Selection { get; }
    }
}
