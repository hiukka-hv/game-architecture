using System;
using System.Globalization;
using System.Threading.Tasks;
using UnityArchitect.Systems.Tutorial;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// Tells the tutorial service about a level flow: the start signal with the level number as argument when an
    /// attempt begins and the mode's opening is over, and the end signal with the <see cref="LevelResult"/> when it ends, after stopping any tutorial
    /// still running so a level's tutorial never outlives the level. While a route transition still covers the
    /// screen (the loading screen when the gameplay route opens), or the mode reports
    /// <see cref="LevelMode.IsOpening"/>, the start signal waits, and is dropped when the level ends first. Signal names come from <see cref="GameplayConfig"/>. Main thread only.
    /// </summary>
    internal sealed class LevelTutorialSignals
    {
        private readonly ITutorialService _tutorials;
        private readonly LevelTutorialSettings _settings;
        private readonly Func<bool> _isTransitioning;
        private LevelSession _current;
        private LevelMode _mode;

        /// <param name="isTransitioning">True while a route transition covers the screen; null never waits.</param>
        public LevelTutorialSignals(ITutorialService tutorials, LevelTutorialSettings settings,
            Func<bool> isTransitioning = null)
        {
            _tutorials = tutorials ?? throw new ArgumentNullException(nameof(tutorials));
            _settings = settings;
            _isTransitioning = isTransitioning;
        }

        public void Attach(GameplayLevelFlow flow)
        {
            _mode = flow.Mode;
            flow.LevelStarted += session => _current = session;
            flow.LevelBegun += OnBegun;
            flow.LevelEnded += OnEnded;
        }

        private void OnBegun(LevelSession session)
        {
            if (_current != session || string.IsNullOrEmpty(_settings.StartSignal))
            {
                return;
            }

            if (MustWait(session))
            {
                _ = RaiseStartAfterTransitionAsync(session);
                return;
            }

            RaiseStart(session);
        }

        private async Task RaiseStartAfterTransitionAsync(LevelSession session)
        {
            try
            {
                while (_current == session && MustWait(session))
                {
                    await Task.Yield();
                }

                if (_current == session)
                {
                    RaiseStart(session);
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private bool MustWait(LevelSession session)
        {
            return (_isTransitioning != null && _isTransitioning()) || _mode.IsOpening(session);
        }

        private void RaiseStart(LevelSession session)
        {
            _tutorials.Raise(new TutorialSignal(_settings.StartSignal,
                session.LevelNumber.ToString(CultureInfo.InvariantCulture)));
        }

        private void OnEnded(LevelSession session, string result)
        {
            _current = null;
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
