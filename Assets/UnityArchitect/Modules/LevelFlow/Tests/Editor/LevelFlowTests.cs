using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace UnityArchitect.Systems.LevelFlow.Tests
{
    public sealed class LevelFlowTests
    {
        private static readonly LevelSelection First = new LevelSelection("campaign", 1, "level/variant");

        [Test]
        public async Task LossWithoutReviveSettlesAndRetryCreatesNewAttempt()
        {
            var flow = new TestFlow(new Progression());
            Assert.That(await flow.StartAsync(First), Is.True);
            LevelRun failed = flow.Run;

            Assert.That(flow.ReportLose(failed.Id), Is.True);
            Assert.That(flow.State, Is.EqualTo(LevelFlowState.Lost));
            Assert.That(await flow.ReviveAsync(), Is.False);
            Assert.That(await flow.RetryAsync(), Is.True);
            Assert.That(flow.Run.Selection, Is.SameAs(First));
            Assert.That(flow.Run.Id, Is.Not.EqualTo(failed.Id));
            Assert.That(await flow.ReportWinAsync(failed.Id), Is.False);
            await flow.ExitAsync();
        }

        [Test]
        public async Task PlayAsync_AfterALossOrWhilePlaying_StartsTheGivenLevelAsANewAttempt()
        {
            var second = new LevelSelection("campaign", 2, "level/two");
            var flow = new TestFlow(new Progression());
            Assert.That(await flow.PlayAsync(second), Is.False, "Nothing to replace while idle.");
            await flow.StartAsync(First);
            LevelRun first = flow.Run;

            Assert.That(flow.ReportLose(first.Id), Is.True);
            Assert.That(await flow.PlayAsync(second), Is.True);
            Assert.That(flow.Run.Selection, Is.SameAs(second));
            Assert.That(flow.State, Is.EqualTo(LevelFlowState.Playing));
            Assert.That(await flow.PlayAsync(First), Is.True, "Switching while playing is allowed.");
            Assert.That(flow.Run.Selection, Is.SameAs(First));
            await flow.ExitAsync();
        }

        [Test]
        public async Task RetryAsync_WhilePlayingOrAfterAWin_StartsTheSameLevelAsANewAttempt()
        {
            var flow = new TestFlow(new Progression());
            await flow.StartAsync(First);
            LevelRun paused = flow.Run;

            Assert.That(await flow.RetryAsync(), Is.True, "Retrying while playing, e.g. from pause, is allowed.");
            Assert.That(flow.Run.Selection, Is.SameAs(First));
            Assert.That(flow.Run.Id, Is.Not.EqualTo(paused.Id));
            Assert.That(await flow.ReportWinAsync(flow.Run.Id), Is.True);
            Assert.That(flow.State, Is.EqualTo(LevelFlowState.Won));
            Assert.That(await flow.RetryAsync(), Is.True);
            Assert.That(flow.State, Is.EqualTo(LevelFlowState.Playing));
            await flow.ExitAsync();
        }

        [Test]
        public async Task RetryAsync_WhileLoadingOrAwaitingRevive_IsRefused()
        {
            var loading = new TestFlow(new Progression()) { BlockPreparation = true };
            Task<bool> start = loading.StartAsync(First);
            Assert.That(await loading.RetryAsync(), Is.False);
            await loading.ExitAsync();
            Assert.That(start.IsCanceled, Is.True);

            var reviving = new TestFlow(new Progression(), new Revive());
            await reviving.StartAsync(First);
            Assert.That(reviving.ReportLose(reviving.Run.Id), Is.True);
            Assert.That(await reviving.RetryAsync(), Is.False);
            await reviving.ExitAsync();
        }

        [Test]
        public async Task SaveFailureKeepsRunAndAllowsOnlyOneSuccessfulAdvance()
        {
            var progression = new Progression { Fail = true };
            var flow = new TestFlow(progression);
            await flow.StartAsync(First);
            LevelRun run = flow.Run;

            Assert.ThrowsAsync<InvalidOperationException>(async () => await flow.ReportWinAsync(run.Id));
            Assert.That(flow.State, Is.EqualTo(LevelFlowState.WinPendingSave));
            Assert.That(await flow.NextAsync(), Is.False);
            progression.Fail = false;
            Assert.That(await flow.RetryWinSaveAsync(), Is.True);
            Assert.That(progression.LastCommitted, Is.SameAs(run));
            Assert.That(await flow.ReportWinAsync(run.Id), Is.False);
            Assert.That(await flow.NextAsync(), Is.True);
            Assert.That(await flow.ReportWinAsync(flow.Run.Id), Is.True);
            Assert.That(flow.HasNext, Is.False);
            await flow.ExitAsync();
        }

        [Test]
        public async Task RetryAfterAFailedWinSave_StartsTheLevelAgain()
        {
            var flow = new TestFlow(new Progression { Fail = true });
            await flow.StartAsync(First);
            LevelRun run = flow.Run;
            Assert.ThrowsAsync<InvalidOperationException>(async () => await flow.ReportWinAsync(run.Id));

            Assert.That(await flow.RetryAsync(), Is.True);

            Assert.That(flow.State, Is.EqualTo(LevelFlowState.Playing));
            Assert.That(flow.Run, Is.Not.SameAs(run));
            await flow.ExitAsync();
        }

        [Test]
        public async Task ReviveKeepsAttemptAndDeclineSettlesLoss()
        {
            var flow = new TestFlow(new Progression(), new Revive());
            await flow.StartAsync(First);
            LevelRun run = flow.Run;

            Assert.That(flow.ReportLose(run.Id), Is.True);
            Assert.That(flow.State, Is.EqualTo(LevelFlowState.AwaitingRevive));
            Assert.That(await flow.ReviveAsync(), Is.True);
            Assert.That(flow.Run, Is.SameAs(run));
            Assert.That(flow.State, Is.EqualTo(LevelFlowState.Playing));
            Assert.That(flow.ReportLose(run.Id), Is.True);
            Assert.That(flow.DeclineRevive(), Is.True);
            Assert.That(flow.State, Is.EqualTo(LevelFlowState.Lost));
            await flow.ExitAsync();
        }

        [Test]
        public async Task ExitDuringPreparationCancelsAndReleasesExactlyOnce()
        {
            var flow = new TestFlow(new Progression()) { BlockPreparation = true };
            Task<bool> start = flow.StartAsync(First);
            Assert.That(await flow.StartAsync(First), Is.False);

            await flow.ExitAsync();

            Assert.That(start.IsCanceled, Is.True);
            Assert.That(flow.Releases, Is.EqualTo(1));
            Assert.That(flow.Run, Is.Null);
            Assert.That(flow.State, Is.EqualTo(LevelFlowState.Idle));
        }

        [Test]
        public async Task CancelledPreparationLeavesLoadFailedAndRetryRecovers()
        {
            var flow = new TestFlow(new Progression()) { BlockPreparation = true };
            using (var cancellation = new CancellationTokenSource())
            {
                Task<bool> start = flow.StartAsync(First, cancellation.Token);
                cancellation.Cancel();
                Assert.ThrowsAsync<TaskCanceledException>(async () => await start);
            }

            Assert.That(flow.State, Is.EqualTo(LevelFlowState.LoadFailed));
            Assert.That(flow.Releases, Is.EqualTo(1));
            flow.BlockPreparation = false;
            Assert.That(await flow.RetryAsync(), Is.True);
            Assert.That(flow.State, Is.EqualTo(LevelFlowState.Playing));
            await flow.ExitAsync();
        }

        [Test]
        public async Task ExitFailureKeepsTheRunAndCanBeRetried()
        {
            var flow = new TestFlow(new Progression());
            await flow.StartAsync(First);
            flow.FailRelease = true;

            Assert.ThrowsAsync<InvalidOperationException>(async () => await flow.ExitAsync());
            Assert.That(flow.Run, Is.Not.Null);
            Assert.That(flow.State, Is.EqualTo(LevelFlowState.Playing));
            flow.FailRelease = false;
            await flow.ExitAsync();

            Assert.That(flow.Run, Is.Null);
            Assert.That(flow.State, Is.EqualTo(LevelFlowState.Idle));
        }

        // Implements gameplay hooks for the lifetime of one test on the test thread.
        private sealed class TestFlow : LevelFlowBase
        {
            public TestFlow(ILevelProgression progression, ILevelRevive revive = null)
                : base(progression, revive)
            {
            }

            public bool BlockPreparation { get; set; }
            public bool FailRelease { get; set; }
            public int Releases { get; private set; }

            protected override Task PrepareLevelAsync(LevelRun run, CancellationToken token)
            {
                return BlockPreparation ? Task.Delay(Timeout.Infinite, token) : Task.CompletedTask;
            }

            protected override void BeginGameplay(LevelRun run)
            {
            }

            protected override Task ReleaseGameplayAsync(LevelRun run)
            {
                Releases++;
                return FailRelease
                    ? Task.FromException(new InvalidOperationException("Release failed."))
                    : Task.CompletedTask;
            }
        }

        // Records commits during one test on the test thread.
        private sealed class Progression : ILevelProgression
        {
            public bool Fail { get; set; }
            public LevelRun LastCommitted { get; private set; }

            public Task<LevelSelection> CommitWinAsync(LevelRun run, CancellationToken cancellationToken)
            {
                if (Fail)
                {
                    throw new InvalidOperationException("Progress unavailable.");
                }

                LastCommitted = run;
                return Task.FromResult(run.Selection.Number == 1
                    ? new LevelSelection("campaign", 2, "level/final")
                    : null);
            }
        }

        // Supplies a successful recovery during one test on the test thread.
        private sealed class Revive : ILevelRevive
        {
            public bool CanRevive(LevelRun run) => true;

            public Task<bool> TryReviveAsync(LevelRun run, CancellationToken cancellationToken)
            {
                return Task.FromResult(true);
            }
        }
    }
}
