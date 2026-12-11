using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Tutorial
{
    /// <summary>
    /// A tutorial: its id (the key it is saved under once done), what starts it, and its steps in order. Immutable.
    /// </summary>
    public sealed class TutorialDefinition
    {
        public TutorialDefinition(string id, ITutorialCondition start, IReadOnlyList<TutorialStep> steps)
        {
            if (string.IsNullOrEmpty(id))
            {
                throw new ArgumentException("A tutorial needs an id.", nameof(id));
            }

            if (steps == null || steps.Count == 0)
            {
                throw new ArgumentException($"Tutorial '{id}' has no steps.", nameof(steps));
            }

            Id = id;
            Start = start ?? throw new ArgumentNullException(nameof(start));
            Steps = steps;
        }

        public string Id { get; }
        public ITutorialCondition Start { get; }
        public IReadOnlyList<TutorialStep> Steps { get; }
    }
}
