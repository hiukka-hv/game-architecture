using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Game.Gameplay;
using NUnit.Framework;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.LevelFlow;

namespace Game.Tests.Gameplay
{
    public sealed partial class GameplayLevelModeTests
    {
        [Test]
        public async Task Debug_WinAndLoseShowOnlyWhilePlaying_AndGoThroughTheFlow()
        {
            var mode = new RecordingMode();
            GameplayLevelFlow flow = CreateFlow(mode);
            var section = new LevelDebugSection(new Levels(flow), () => flow.Session);
            DebugPage page = section.CreatePage();

            Assert.That(Visible(page, "Win now"), Is.False, "outside a level");
            await flow.StartAsync(First);
            Assert.That(Visible(page, "Win now"), Is.True);

            await Button(page, "Lose now").ExecuteAsync(CancellationToken.None);

            Assert.That(flow.State, Is.EqualTo(LevelFlowState.Lost));
            Assert.That(mode.Session.LoseReason, Is.EqualTo(LevelDebugSection.LoseReason));
            Assert.That(Visible(page, "Lose now"), Is.False);
            await flow.ExitAsync();
        }

        [Test]
        public async Task Debug_WinNowSavesTheWin()
        {
            var mode = new RecordingMode();
            GameplayLevelFlow flow = CreateFlow(mode);
            DebugPage page = new LevelDebugSection(new Levels(flow), () => flow.Session).CreatePage();
            await flow.StartAsync(First);

            await Button(page, "Win now").ExecuteAsync(CancellationToken.None);

            Assert.That(flow.State, Is.EqualTo(LevelFlowState.Won));
            await flow.ExitAsync();
        }

        [Test]
        public async Task Debug_BackReplayAndNextOpenTheLevelsAroundTheCurrentOne_FromAnyState()
        {
            var mode = new RecordingMode();
            GameplayLevelFlow flow = CreateFlow(mode);
            var levels = new PickedLevels(flow);
            var section = new LevelDebugSection(levels, () => flow.Session);
            DebugPage page = section.CreatePage();
            await flow.StartAsync(First);
            await Button(page, "Lose now").ExecuteAsync(CancellationToken.None);

            await Button(page, "Next").ExecuteAsync(CancellationToken.None);
            await Button(page, "Replay").ExecuteAsync(CancellationToken.None);
            await section.NextShortcut.ExecuteAsync(CancellationToken.None);

            Assert.That(levels.Picked, Is.EqualTo(new[] { 2, 1, 2 }));
            Assert.That(section.BackShortcut.IsVisible, Is.True);
            Assert.That(() => Button(page, "Back").ExecuteAsync(CancellationToken.None),
                Throws.InvalidOperationException, "level 1 has no level before it");
            await flow.ExitAsync();
            Assert.That(section.NextShortcut.IsVisible, Is.False, "outside a level");
        }

        [Test]
        public async Task Debug_LevelJumpsGoThroughTheSavingPlay()
        {
            var mode = new RecordingMode();
            GameplayLevelFlow flow = CreateFlow(mode);
            var levels = new PickedLevels(flow);
            var saved = new System.Collections.Generic.List<int>();
            var section = new LevelDebugSection(levels, () => flow.Session, number =>
            {
                saved.Add(number);
                return Task.FromResult(true);
            });
            DebugPage page = section.CreatePage();
            await flow.StartAsync(First);

            await Button(page, "Next").ExecuteAsync(CancellationToken.None);
            await section.NextShortcut.ExecuteAsync(CancellationToken.None);

            Assert.That(saved, Is.EqualTo(new[] { 2, 2 }));
            Assert.That(levels.Picked, Is.Empty, "the open-only path is not used");
            await flow.ExitAsync();
        }

        private static DebugButton Button(DebugPage page, string label) => page.Controls.OfType<DebugActionRow>()
            .SelectMany(row => row.Buttons).Single(button => button.Label == label);

        // A button shows with the action row that holds it.
        private static bool Visible(DebugPage page, string label)
        {
            DebugControl control = page.Controls.OfType<DebugActionRow>()
                .Single(row => row.Buttons.Any(button => button.Label == label));
            return control.VisibleWhen == null || control.VisibleWhen();
        }

        // Records the levels the debug asks for; the test flow has no campaign to open them.
        private sealed class PickedLevels : IGameplayLevels
        {
            private readonly GameplayLevelFlow _flow;

            public PickedLevels(GameplayLevelFlow flow) => _flow = flow;

            public System.Collections.Generic.List<int> Picked { get; } = new System.Collections.Generic.List<int>();
            public LevelFlowState State => _flow.State;
            public bool HasNext => false;
            public int LevelNumber => _flow.Run?.Selection.Number ?? 0;
            public bool CanSkip => false;

            public event Action<LevelOutcome> OutcomeSettled
            {
                add { }
                remove { }
            }

            public Task<bool> RetryAsync() => Task.FromResult(false);
            public Task<bool> NextAsync() => Task.FromResult(false);
            public Task<bool> SkipAsync() => Task.FromResult(false);

            public Task<bool> PlayLevelAsync(int number)
            {
                Picked.Add(number);
                return Task.FromResult(true);
            }
        }

        private sealed class Levels : IGameplayLevels
        {
            private readonly GameplayLevelFlow _flow;

            public Levels(GameplayLevelFlow flow) => _flow = flow;

            public LevelFlowState State => _flow.State;
            public bool HasNext => _flow.HasNext;
            public int LevelNumber => _flow.Run?.Selection.Number ?? 0;
            public bool CanSkip => _flow.CanSkip;

            public event Action<LevelOutcome> OutcomeSettled
            {
                add { }
                remove { }
            }

            public Task<bool> RetryAsync() => _flow.RetryAsync();
            public Task<bool> NextAsync() => _flow.NextAsync();
            public Task<bool> SkipAsync() => _flow.SkipAsync();
            public Task<bool> PlayLevelAsync(int number) => _flow.PlayLevelAsync(number);
        }
    }
}
