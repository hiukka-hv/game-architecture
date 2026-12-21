using System;
using System.Collections.Generic;
using System.Linq;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Analytics;

namespace Game.Gameplay
{
    /// <summary>
    /// Tracks <c>level_start</c> and <c>level_end</c> for every attempt of a <see cref="GameplayLevelFlow"/>, with
    /// <c>level</c>, <c>play_type</c>, <c>play_index</c> and <c>lose_index</c>; the end adds <c>result</c>,
    /// <c>lose_by</c> and <c>play_duration</c> in milliseconds. Attempt counts are per level and last for the app
    /// session. <c>level_exit</c> (the end's parameters, <c>result</c> <c>exit</c>) is sent each time the app goes to
    /// the background mid-level, because the player may never come back to end it; a full-screen ad over the game is no
    /// leave. Games add parameters with
    /// <see cref="ILevelAnalyticsContributor"/>.
    /// </summary>
    public sealed class LevelAnalytics : ILevelAnalytics
    {
        public const string StartEvent = "level_start";
        public const string EndEvent = "level_end";
        public const string ExitEvent = "level_exit";
        public const string ExitResult = "exit";

        /// <summary>The first attempt after entering gameplay.</summary>
        public const string PlayHome = "home";

        /// <summary>Another attempt at the same level: a retry or a replay.</summary>
        public const string PlayRestart = "restart";

        /// <summary>A different level without leaving gameplay: the next level or a skip.</summary>
        public const string PlayNext = "win_continue";

        private readonly IAnalyticsService _analytics;
        private readonly Func<double> _clock;
        private readonly IUnityLifecycle _lifecycle;
        private readonly Func<bool> _adShowing;
        private readonly Dictionary<string, Counts> _counts = new Dictionary<string, Counts>();

        /// <param name="analytics">Null when the game has no analytics: nothing is tracked.</param>
        /// <param name="clock">Seconds that keep running while the game is paused, for play durations.</param>
        /// <param name="lifecycle">App pause and focus, for <c>level_exit</c>; null sends no exit.</param>
        /// <param name="adShowing">Whether a full-screen ad covers the game, which pauses the app too; null for no ads.
        /// </param>
        public LevelAnalytics(IAnalyticsService analytics, Func<double> clock, IUnityLifecycle lifecycle = null,
            Func<bool> adShowing = null)
        {
            _adShowing = adShowing;
            _lifecycle = lifecycle;
            _analytics = analytics;
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        /// <summary>Tracks the attempts of one flow, from entering gameplay until leaving it.</summary>
        public void Attach(GameplayLevelFlow flow, IEnumerable<ILevelAnalyticsContributor> contributors)
        {
            if (flow == null)
            {
                throw new ArgumentNullException(nameof(flow));
            }

            if (_analytics == null)
            {
                return;
            }

            new Tracker(this, (contributors ?? Enumerable.Empty<ILevelAnalyticsContributor>()).ToList()).Attach(flow);
        }

        private Counts CountsOf(LevelSession session)
        {
            string key = session.ModeId + ":" + session.LevelNumber;
            if (!_counts.TryGetValue(key, out Counts counts))
            {
                counts = new Counts();
                _counts[key] = counts;
            }

            return counts;
        }

        private sealed class Counts
        {
            public int Plays;
            public int Loses;
        }

        private sealed class Tracker
        {
            private readonly LevelAnalytics _owner;
            private readonly IReadOnlyList<ILevelAnalyticsContributor> _contributors;
            private int _previousLevel;
            private string _playType;
            private double _startedAt;
            private LevelSession _running;
            private bool _inBackground;

            public Tracker(LevelAnalytics owner, IReadOnlyList<ILevelAnalyticsContributor> contributors)
            {
                _owner = owner;
                _contributors = contributors;
            }

            public void Attach(GameplayLevelFlow flow)
            {
                flow.LevelStarted += OnStarted;
                flow.LevelEnded += OnEnded;
            }

            private void OnStarted(LevelSession session)
            {
                _playType = _previousLevel == 0 ? PlayHome
                    : _previousLevel == session.LevelNumber ? PlayRestart : PlayNext;
                _previousLevel = session.LevelNumber;
                _startedAt = _owner._clock();
                _owner.CountsOf(session).Plays++;
                Track(StartEvent, session, Common(session));
                Watch(session);
            }

            private void OnEnded(LevelSession session, string result)
            {
                Watch(null);
                if (result == LevelResult.Lose)
                {
                    _owner.CountsOf(session).Loses++;
                }

                Track(EndEvent, session, Ended(session, result));
            }

            private Dictionary<string, AnalyticsValue> Ended(LevelSession session, string result)
            {
                Dictionary<string, AnalyticsValue> parameters = Common(session);
                parameters["result"] = AnalyticsValue.FromString(result);
                parameters["lose_by"] = AnalyticsValue.FromString(
                    result == LevelResult.Lose ? session.LoseReason : string.Empty);
                parameters["play_duration"] = AnalyticsValue.FromInteger(
                    (long)Math.Round(Math.Max(0d, _owner._clock() - _startedAt) * 1000d));
                return parameters;
            }

            /// <summary>Listens to the app only while an attempt runs, so nothing outlives gameplay.</summary>
            private void Watch(LevelSession session)
            {
                IUnityLifecycle lifecycle = _owner._lifecycle;
                if (lifecycle != null && _running == null && session != null)
                {
                    lifecycle.PauseChanged += OnPauseChanged;
                    lifecycle.FocusChanged += OnFocusChanged;
                }
                else if (lifecycle != null && _running != null && session == null)
                {
                    lifecycle.PauseChanged -= OnPauseChanged;
                    lifecycle.FocusChanged -= OnFocusChanged;
                }

                _running = session;
                _inBackground = false;
            }

            private void OnPauseChanged(bool paused)
            {
                OnBackground(paused);
            }

            private void OnFocusChanged(bool hasFocus)
            {
                OnBackground(!hasFocus);
            }

            // Pause and lost focus both come when the app leaves, so one leave sends one exit; coming back resets it.
            private void OnBackground(bool inBackground)
            {
                bool left = inBackground && !_inBackground;
                _inBackground = inBackground;
                if (left && _running != null && _owner._adShowing?.Invoke() != true)
                {
                    Track(ExitEvent, _running, Ended(_running, ExitResult));
                }
            }

            private Dictionary<string, AnalyticsValue> Common(LevelSession session)
            {
                Counts counts = _owner.CountsOf(session);
                return new Dictionary<string, AnalyticsValue>
                {
                    ["level"] = AnalyticsValue.FromInteger(session.LevelNumber),
                    ["play_type"] = AnalyticsValue.FromString(_playType ?? PlayHome),
                    ["play_index"] = AnalyticsValue.FromInteger(counts.Plays),
                    ["lose_index"] = AnalyticsValue.FromInteger(counts.Loses),
                };
            }

            private void Track(string eventName, LevelSession session, Dictionary<string, AnalyticsValue> parameters)
            {
                foreach (ILevelAnalyticsContributor contributor in _contributors)
                {
                    contributor.Fill(session, eventName, parameters);
                }

                _owner._analytics.Track(eventName, parameters);
            }
        }
    }
}
