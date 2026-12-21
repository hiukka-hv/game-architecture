using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Game.Gameplay;
using NUnit.Framework;
using UnityArchitect.Systems.Analytics;

namespace Game.Tests.Gameplay
{
    public sealed partial class GameplayLevelModeTests
    {
        [Test]
        public async Task Analytics_TracksEachAttemptWithItsPlayTypeCountsAndResult()
        {
            var mode = new RecordingMode();
            GameplayLevelFlow flow = CreateFlow(mode);
            var analytics = new FakeAnalytics();
            double now = 10d;
            new LevelAnalytics(analytics, () => now).Attach(flow, new ILevelAnalyticsContributor[] { new Moves() });

            await flow.StartAsync(First);
            now = 25.5d;
            mode.Session.ReportLose("out_of_time");
            await flow.RetryAsync();
            await flow.ExitAsync();

            Assert.That(analytics.Names, Is.EqualTo(new[] { "level_start", "level_end", "level_start", "level_end" }));
            Assert.That(analytics.Value(0, "play_type"), Is.EqualTo(AnalyticsValue.FromString("home")));
            Assert.That(analytics.Value(0, "moves"), Is.EqualTo(AnalyticsValue.FromInteger(3)), "a game adds its own");
            Assert.That(analytics.Value(1, "result"), Is.EqualTo(AnalyticsValue.FromString("lose")));
            Assert.That(analytics.Value(1, "lose_by"), Is.EqualTo(AnalyticsValue.FromString("out_of_time")));
            Assert.That(analytics.Value(1, "play_duration"), Is.EqualTo(AnalyticsValue.FromInteger(15500)), "milliseconds");
            Assert.That(analytics.Value(2, "play_type"), Is.EqualTo(AnalyticsValue.FromString("restart")));
            Assert.That(analytics.Value(2, "play_index"), Is.EqualTo(AnalyticsValue.FromInteger(2)));
            Assert.That(analytics.Value(2, "lose_index"), Is.EqualTo(AnalyticsValue.FromInteger(1)));
            Assert.That(analytics.Value(3, "result"), Is.EqualTo(AnalyticsValue.FromString("quit")),
                "leaving a running attempt ends it as a quit");
        }

        [Test]
        public async Task Analytics_ARevivedAttemptEndsOnceWhenWon()
        {
            var mode = new RecordingMode { Revives = true };
            GameplayLevelFlow flow = CreateFlow(mode);
            var analytics = new FakeAnalytics();
            new LevelAnalytics(analytics, () => 0d).Attach(flow, null);

            await flow.StartAsync(First);
            mode.Session.ReportLose();
            await flow.ReviveAsync();
            await mode.Session.ReportWinAsync();
            await flow.ExitAsync();

            Assert.That(analytics.Names, Is.EqualTo(new[] { "level_start", "level_end" }));
            Assert.That(analytics.Value(1, "result"), Is.EqualTo(AnalyticsValue.FromString("win")));
        }

        [Test]
        public async Task Analytics_SendsExitOncePerAttemptWhenTheAppLeavesMidLevel()
        {
            var mode = new RecordingMode();
            GameplayLevelFlow flow = CreateFlow(mode);
            var analytics = new FakeAnalytics();
            var lifecycle = new FakeLifecycle();
            double now = 0d;
            new LevelAnalytics(analytics, () => now, lifecycle).Attach(flow, null);

            await flow.StartAsync(First);
            now = 4d;
            lifecycle.Focus(false);
            lifecycle.Pause(true);
            lifecycle.Pause(false);
            lifecycle.Focus(true);
            lifecycle.Focus(false);
            mode.Session.ReportLose();
            await flow.RetryAsync();
            lifecycle.Pause(true);
            await flow.ExitAsync();
            lifecycle.Focus(false);

            Assert.That(analytics.Names, Is.EqualTo(new[]
            {
                "level_start", "level_exit", "level_exit", "level_end", "level_start", "level_exit", "level_end",
            }), "each leave sends one exit, pause and lost focus together count once");
            Assert.That(analytics.Value(1, "result"), Is.EqualTo(AnalyticsValue.FromString("exit")));
            Assert.That(analytics.Value(1, "play_duration"), Is.EqualTo(AnalyticsValue.FromInteger(4000)));
            Assert.That(analytics.Value(1, "lose_index"), Is.EqualTo(AnalyticsValue.FromInteger(0)));
            Assert.That(lifecycle.Listeners, Is.EqualTo(0), "nothing listens once gameplay is left");
        }

        [Test]
        public async Task Analytics_AnAdOverTheLevelIsNoExit()
        {
            var mode = new RecordingMode();
            GameplayLevelFlow flow = CreateFlow(mode);
            var analytics = new FakeAnalytics();
            var lifecycle = new FakeLifecycle();
            bool adShowing = true;
            new LevelAnalytics(analytics, () => 0d, lifecycle, () => adShowing).Attach(flow, null);

            await flow.StartAsync(First);
            lifecycle.Focus(false);
            lifecycle.Pause(true);
            lifecycle.Pause(false);
            lifecycle.Focus(true);
            Assert.That(analytics.Names, Is.EqualTo(new[] { "level_start" }));

            adShowing = false;
            lifecycle.Pause(true);
            Assert.That(analytics.Names, Is.EqualTo(new[] { "level_start", "level_exit" }), "a real leave still counts");
            await flow.ExitAsync();
        }

        [Test]
        public async Task Analytics_ReplayMidLevelEndsTheAttemptAsReplay()
        {
            var mode = new RecordingMode();
            GameplayLevelFlow flow = CreateFlow(mode);
            var analytics = new FakeAnalytics();
            new LevelAnalytics(analytics, () => 0d).Attach(flow, null);

            await flow.StartAsync(First);
            await flow.ReplayAsync();
            await flow.ExitAsync();

            Assert.That(analytics.Names, Is.EqualTo(new[] { "level_start", "level_end", "level_start", "level_end" }));
            Assert.That(analytics.Value(1, "result"), Is.EqualTo(AnalyticsValue.FromString("replay")));
            Assert.That(analytics.Value(2, "play_type"), Is.EqualTo(AnalyticsValue.FromString("restart")));
            Assert.That(analytics.Value(3, "result"), Is.EqualTo(AnalyticsValue.FromString("quit")));
        }

        private sealed class FakeLifecycle : UnityArchitect.Platforms.Unity.Lifecycle.IUnityLifecycle
        {
            private Action<bool> _focus;
            private Action<bool> _pause;

            public int Listeners => (_focus?.GetInvocationList().Length ?? 0) +
                (_pause?.GetInvocationList().Length ?? 0);

            public bool HasFocus => true;
            public bool IsPaused => false;
            public bool IsQuitting => false;

            public event Action Updated { add { } remove { } }
            public event Action LateUpdated { add { } remove { } }
            public event Action FixedUpdated { add { } remove { } }
            public event Action LowMemory { add { } remove { } }
            public event Action Quitting { add { } remove { } }

            public event Action<bool> FocusChanged
            {
                add => _focus += value;
                remove => _focus -= value;
            }

            public event Action<bool> PauseChanged
            {
                add => _pause += value;
                remove => _pause -= value;
            }

            public void Focus(bool value) => _focus?.Invoke(value);

            public void Pause(bool value) => _pause?.Invoke(value);
        }

        private sealed class Moves : ILevelAnalyticsContributor
        {
            public void Fill(LevelSession session, string eventName, IDictionary<string, AnalyticsValue> parameters) =>
                parameters["moves"] = AnalyticsValue.FromInteger(3);
        }

        private sealed class FakeAnalytics : IAnalyticsService
        {
            private readonly List<(string Name, IReadOnlyDictionary<string, AnalyticsValue> Values)> _events =
                new List<(string, IReadOnlyDictionary<string, AnalyticsValue>)>();

            public List<string> Names => _events.ConvertAll(e => e.Name);

            public AnalyticsValue Value(int index, string name) => _events[index].Values[name];

            public AnalyticsServiceSnapshot Current => null;

            public event Action<AnalyticsServiceSnapshot> Changed
            {
                add { }
                remove { }
            }

            public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

            public AnalyticsTrackResult Track(string eventName,
                IReadOnlyDictionary<string, AnalyticsValue> properties = null)
            {
                _events.Add((eventName, properties));
                return default;
            }

            public AnalyticsTrackResult Track(AnalyticsEventRequest request) => throw new NotSupportedException();

            public void SetDefaultProperties(IReadOnlyDictionary<string, AnalyticsValue> properties)
            {
            }

            public void SetUserProperty(string name, AnalyticsValue value)
            {
            }

            public void ClearUserProperty(string name)
            {
            }

            public void SetUserProperties(IReadOnlyList<AnalyticsUserProperty> properties)
            {
            }

            public Task SetCollectionEnabledAsync(bool enabled, CancellationToken cancellationToken = default) =>
                Task.CompletedTask;

            public Task FlushAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        }
    }
}
