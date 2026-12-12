using System;
using UnityArchitect.Systems.Tutorial;

namespace Game.Gameplay
{
    /// <summary>
    /// Tells the tutorial service about a level flow: the start signal with the level number as argument when an
    /// attempt begins, and the end signal with the <see cref="LevelResult"/> when it ends, after stopping any tutorial
    /// still running so a level's tutorial never outlives the level. Signal names come from
    /// <see cref="GameplayConfig"/>. Main thread only.
    /// </summary>
    internal sealed class LevelTutorialSignals
    {
        private readonly ITutorialService _tutorials;
        private readonly LevelTutorialSettings _settings;

        public LevelTutorialSignals(ITutorialService tutorials, LevelTutorialSettings settings)
        {
            _tutorials = tutorials ?? throw new ArgumentNullException(nameof(tutorials));
            _settings = settings;
        }

        public void Attach(GameplayLevelFlow flow)
        {
            flow.LevelStarted += OnStarted;
            flow.LevelEnded += OnEnded;
        }

        private void OnStarted(LevelSession session)
        {
            if (!string.IsNullOrEmpty(_settings.StartSignal))
            {
                _tutorials.Raise(new TutorialSignal(_settings.StartSignal,
                    session.LevelNumber.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            }
        }

        private void OnEnded(LevelSession session, string result)
        {
            if (_settings.StopOnEnd)
            {
                _tutorials.Stop();
            }

            if (!string.IsNullOrEmpty(_settings.EndSignal))
            {
                _tutorials.Raise(new TutorialSignal(_settings.EndSignal, result));
            }
        }
    }

    /// <summary>The signal names a level flow sends to tutorials; empty sends none.</summary>
    internal readonly struct LevelTutorialSettings
    {
        public LevelTutorialSettings(string startSignal, string endSignal, bool stopOnEnd)
        {
            StartSignal = startSignal;
            EndSignal = endSignal;
            StopOnEnd = stopOnEnd;
        }

        public string StartSignal { get; }
        public string EndSignal { get; }
        public bool StopOnEnd { get; }
    }
}
