using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Game.Gameplay;
using NUnit.Framework;
using UnityArchitect.Systems.LevelFlow;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests.Gameplay
{
    // One test per path of the level flow: start, win, lose, revive, pause and the result actions.
    public sealed partial class GameplayLevelModeTests
    {
        [Test]
        public async Task Path_Win_PaysAtOnce_ThenSettlesAfterTheDelayWithTheNextLevel()
        {
            var mode = new RecordingMode();
            var gate = new TaskCompletionSource<bool>();
            GameplayLevelFlow flow = CreateDelayedFlow(mode, gate, out List<LevelOutcome> paid,
                out List<LevelOutcome> settled);
            await flow.StartAsync(First);

            Assert.That(await mode.Session.ReportWinAsync(), Is.True);
            Assert.That(paid, Has.Count.EqualTo(1), "The win pays before the delay.");
            Assert.That(settled, Is.Empty, "The result waits for the delay.");

            gate.SetResult(true);
            await Task.Yield();
            Assert.That(settled, Has.Count.EqualTo(1));
            Assert.That((settled[0].Won, settled[0].HasNext, settled[0].RunId), Is.EqualTo((true, true,
                paid[0].RunId)));
            Assert.That(await flow.NextAsync(), Is.True);
            Assert.That(flow.Run.Selection.Number, Is.EqualTo(2));
            Assert.That(flow.State, Is.EqualTo(LevelFlowState.Playing));
            await flow.ExitAsync();
        }

        [Test]
        public async Task Path_WinThenRetryDuringTheDelay_KeepsThePaidWinAndSkipsItsResult()
        {
            var mode = new RecordingMode();
            var gate = new TaskCompletionSource<bool>();
            GameplayLevelFlow flow = CreateDelayedFlow(mode, gate, out List<LevelOutcome> paid,
                out List<LevelOutcome> settled);
            await flow.StartAsync(First);
            LevelSession won = mode.Session;

            await won.ReportWinAsync();
            Assert.That(await flow.RetryAsync(), Is.True, "Retry from the pause popup during the win delay.");
            gate.SetResult(true);
            await Task.Yield();

            Assert.That(paid, Has.Count.EqualTo(1));
            Assert.That(settled, Is.Empty, "The old attempt's result does not cover the new one.");
            Assert.That(mode.Session, Is.Not.SameAs(won));
            Assert.That(flow.State, Is.EqualTo(LevelFlowState.Playing));
            await flow.ExitAsync();
        }

        [Test]
        public async Task Path_WinThenMenuDuringTheDelay_KeepsThePaidWin()
        {
            var mode = new RecordingMode();
            var gate = new TaskCompletionSource<bool>();
            GameplayLevelFlow flow = CreateDelayedFlow(mode, gate, out List<LevelOutcome> paid,
                out List<LevelOutcome> settled);
            await flow.StartAsync(First);

            await mode.Session.ReportWinAsync();
            await flow.ExitAsync();
            gate.SetResult(true);
            await Task.Yield();

            Assert.That(paid, Has.Count.EqualTo(1));
            Assert.That(settled, Is.Empty);
            Assert.That(flow.State, Is.EqualTo(LevelFlowState.Idle));
        }

        [Test]
        public async Task Path_PauseRetryWhilePlaying_EndsTheAttemptAsQuitAndStartsAFreshOne()
        {
            var mode = new RecordingMode();
            GameplayLevelFlow flow = CreateFlow(mode);
            var ended = new List<string>();
            flow.LevelEnded += (_, result) => ended.Add(result);
            await flow.StartAsync(First);
            LevelSession first = mode.Session;

            Assert.That(await flow.RetryAsync(), Is.True);

            Assert.That(ended, Is.EqualTo(new[] { LevelResult.Quit }));
            Assert.That(_resources.Handles[0].IsReleased, Is.True);
            Assert.That(mode.Session, Is.Not.SameAs(first));
            Assert.That(mode.Session.Run.Selection, Is.SameAs(First));
            await flow.ExitAsync();
        }

        [Test]
        public async Task Path_LoseWithRevive_WaitsForTheOfferAndRefusesRetry_ThenResumesTheSameAttempt()
        {
            var mode = new RecordingMode { Revives = true };
            var gate = new TaskCompletionSource<bool>();
            gate.SetResult(true);
            GameplayLevelFlow flow = CreateDelayedFlow(mode, gate, out List<LevelOutcome> paid,
                out List<LevelOutcome> settled);
            await flow.StartAsync(First);
            LevelSession session = mode.Session;

            Assert.That(session.ReportLose(), Is.True);
            await Task.Yield();
            Assert.That(flow.State, Is.EqualTo(LevelFlowState.AwaitingRevive));
            Assert.That(settled, Is.Empty, "No result while the revive offer is open.");
            Assert.That(await flow.RetryAsync(), Is.False, "Retry waits for the revive offer.");

            Assert.That(await session.ReviveAsync(), Is.True, "The mode's revive popup resumes the attempt.");
            Assert.That(flow.State, Is.EqualTo(LevelFlowState.Playing));
            Assert.That(mode.Session, Is.SameAs(session));
            Assert.That(await session.ReviveAsync(), Is.False, "Nothing awaits revival while playing.");
            Assert.That(paid, Is.Empty, "A loss pays nothing.");
            await flow.ExitAsync();
        }

        [Test]
        public async Task Path_LoseWithReviveDeclined_SettlesTheLossThatRetries()
        {
            var mode = new RecordingMode { Revives = true };
            var gate = new TaskCompletionSource<bool>();
            gate.SetResult(true);
            GameplayLevelFlow flow = CreateDelayedFlow(mode, gate, out List<LevelOutcome> paid,
                out List<LevelOutcome> settled);
            var ended = new List<string>();
            flow.LevelEnded += (_, result) => ended.Add(result);
            await flow.StartAsync(First);
            LevelSession session = mode.Session;
            session.ReportLose();

            Assert.That(session.DeclineRevive(), Is.True, "The mode's revive popup gives up the revival.");
            await Task.Yield();

            Assert.That(flow.State, Is.EqualTo(LevelFlowState.Lost));
            Assert.That(settled, Has.Count.EqualTo(1));
            Assert.That(settled[0].Won, Is.False);
            Assert.That(ended, Is.EqualTo(new[] { LevelResult.Lose }));
            Assert.That(session.DeclineRevive(), Is.False, "Already settled.");
            Assert.That(await flow.RetryAsync(), Is.True);
            await flow.ExitAsync();
        }

        [Test]
        public async Task Path_LoseWithoutRevive_SettlesALossThatRetries()
        {
            var mode = new RecordingMode();
            var gate = new TaskCompletionSource<bool>();
            gate.SetResult(true);
            GameplayLevelFlow flow = CreateDelayedFlow(mode, gate, out List<LevelOutcome> paid,
                out List<LevelOutcome> settled);
            await flow.StartAsync(First);

            Assert.That(mode.Session.ReportLose(), Is.True);
            await Task.Yield();

            Assert.That(settled, Has.Count.EqualTo(1));
            Assert.That(settled[0].Won, Is.False);
            Assert.That(paid, Is.Empty);
            Assert.That(await flow.RetryAsync(), Is.True);
            Assert.That(flow.State, Is.EqualTo(LevelFlowState.Playing));
            await flow.ExitAsync();
        }

        [Test]
        public async Task Win_WhoseSaveFails_IsSavedAgainAndSettlesOnce()
        {
            var mode = new RecordingMode();
            var progression = new Progression { Failures = 2 };
            GameplayLevelFlow flow = CreateFlow(mode, progression);
            var settled = new List<LevelOutcome>();
            flow.OutcomeSettled += settled.Add;
            flow.WaitWinSaveRetry = _ => Task.CompletedTask;
            await flow.StartAsync(First);
            ExpectSaveWarnings(2);

            Assert.That(await mode.Session.ReportWinAsync(), Is.True);

            Assert.That(progression.Commits, Is.EqualTo(3));
            Assert.That(flow.State, Is.EqualTo(LevelFlowState.Won));
            Assert.That(settled, Has.Count.EqualTo(1));
            await flow.ExitAsync();
        }

        [Test]
        public async Task Win_WhoseSaveKeepsFailing_ReportsTheErrorAndCanBePlayedAgain()
        {
            var mode = new RecordingMode();
            GameplayLevelFlow flow = CreateFlow(mode, new Progression { Failures = 3 });
            flow.WaitWinSaveRetry = _ => Task.CompletedTask;
            await flow.StartAsync(First);
            ExpectSaveWarnings(2);

            Exception failure = null;
            try
            {
                await mode.Session.ReportWinAsync();
            }
            catch (InvalidOperationException exception)
            {
                failure = exception;
            }

            Assert.That(failure, Is.Not.Null);
            Assert.That(flow.State, Is.EqualTo(LevelFlowState.WinPendingSave));
            Assert.That(await flow.RetryAsync(), Is.True);
            Assert.That(flow.State, Is.EqualTo(LevelFlowState.Playing));
            await flow.ExitAsync();
        }

        [Test]
        public async Task Win_WhenThePlayerLeavesBeforeTheNextSave_IsNotSavedAgain()
        {
            var mode = new RecordingMode();
            var gate = new TaskCompletionSource<bool>();
            var progression = new Progression { Failures = 1 };
            GameplayLevelFlow flow = CreateFlow(mode, progression);
            flow.WaitWinSaveRetry = _ => gate.Task;
            await flow.StartAsync(First);
            ExpectSaveWarnings(1);
            Task<bool> report = mode.Session.ReportWinAsync();

            await flow.ExitAsync();
            gate.SetResult(true);

            Assert.That(await report, Is.False);
            Assert.That(progression.Commits, Is.EqualTo(1));
        }

        private static void ExpectSaveWarnings(int count)
        {
            for (int i = 0; i < count; i++)
            {
                LogAssert.Expect(LogType.Warning, new Regex("Saving a won level failed"));
            }
        }

        private GameplayLevelFlow CreateDelayedFlow(RecordingMode mode, TaskCompletionSource<bool> gate,
            out List<LevelOutcome> paid, out List<LevelOutcome> settled)
        {
            var payments = new List<LevelOutcome>();
            var outcomes = new List<LevelOutcome>();
            GameplayLevelFlow flow = CreateFlow(mode);
            flow.WinDelay = 1f;
            flow.LoseDelay = 1f;
            flow.WaitOutcomeDelay = _ => gate.Task;
            flow.PayOutcome = outcome =>
            {
                payments.Add(outcome);
                return Task.FromResult(outcome);
            };
            flow.OutcomeSettled += outcomes.Add;
            paid = payments;
            settled = outcomes;
            return flow;
        }
    }
}
