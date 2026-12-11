using System;
using System.Collections.Generic;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.Tutorial;

namespace Game.Tutorial
{
    /// <summary>
    /// Tracks <c>tutorial_step</c> when a step shows and <c>tutorial_complete</c> when a tutorial is done, with
    /// <c>tutorial_id</c> and <c>step</c>, so a funnel shows where players leave. Without analytics nothing is
    /// tracked. Main thread only.
    /// </summary>
    internal sealed class TutorialAnalyticsObserver : IDisposable
    {
        public const string StepEvent = "tutorial_step";
        public const string CompleteEvent = "tutorial_complete";

        private readonly IAnalyticsService _analytics;
        private readonly ITutorialService _service;

        public TutorialAnalyticsObserver(IAnalyticsService analytics, ITutorialService service)
        {
            _analytics = analytics;
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _service.StepShown += OnStepShown;
            _service.TutorialCompleted += OnCompleted;
        }

        public void Dispose()
        {
            _service.StepShown -= OnStepShown;
            _service.TutorialCompleted -= OnCompleted;
        }

        private void OnStepShown(TutorialStep step) => _analytics?.Track(StepEvent,
            new Dictionary<string, AnalyticsValue>
            {
                ["tutorial_id"] = AnalyticsValue.FromString(_service.CurrentTutorialId ?? string.Empty),
                ["step"] = AnalyticsValue.FromString(step.Id),
            });

        private void OnCompleted(string tutorialId) => _analytics?.Track(CompleteEvent,
            new Dictionary<string, AnalyticsValue> { ["tutorial_id"] = AnalyticsValue.FromString(tutorialId) });
    }
}
