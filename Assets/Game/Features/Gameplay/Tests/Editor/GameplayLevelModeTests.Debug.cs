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

        private static DebugButton Button(DebugPage page, string label) => page.Controls.OfType<DebugActionRow>()
            .SelectMany(row => row.Buttons).Single(button => button.Label == label);

        // A button shows with the action row that holds it.
        private static bool Visible(DebugPage page, string label)
        {
            DebugControl control = page.Controls.OfType<DebugActionRow>()
                .Single(row => row.Buttons.Any(button => button.Label == label));
            return control.VisibleWhen == null || control.VisibleWhen();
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
