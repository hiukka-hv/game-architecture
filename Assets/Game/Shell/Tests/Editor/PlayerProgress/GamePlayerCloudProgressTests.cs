using Game.Tests.Samples;
using System;
using System.IO;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using Game.Persistent;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.PlayerProgress;
using UnityArchitect.Systems.Authentication;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Save;
using UnityArchitect.Systems.PlayerProgress;
using State = Game.Persistent.GamePlayerCloudProgressSnapshot.State;

namespace Game.PlayerProgress.Tests
{
    public sealed class GamePlayerCloudProgressTests
    {
        private Fixture _fixture;

        [SetUp]
        public async Task SetUp() => _fixture = await Fixture.CreateAsync();

        [TearDown]
        public async Task TearDown() => await _fixture.DisposeAsync();

        [Test]
        public async Task Close_WhenReadCallbackReenters_DrainsOwnedOperation()
        {
            Task close = null;
            bool closedDuringCallback = true;
            _fixture.Remote.BeforeReadCompletion = () =>
            {
                close = _fixture.Service.CloseAsync();
                closedDuringCallback = close.IsCompleted;
            };

            await _fixture.Service.CheckAsync();
            Assert.That(close, Is.Not.Null);
            await close;
            Assert.That(closedDuringCallback, Is.False);
            int reads = _fixture.Remote.Reads;
            await _fixture.Service.CheckAsync();
            Assert.That(_fixture.Remote.Reads, Is.EqualTo(reads));
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        public async Task Save_WhenBeginFails_ClearsPreparedWithoutSending(bool initial, bool cancel)
        {
            PreparationFailure setup = await PreparationFailure.CreateAsync(initial);
            try
            {
                using (CancellationTokenSource source = new CancellationTokenSource())
                {
                    setup.Save.AfterPrepare = cancel ? (Action)source.Cancel : null;
                    setup.Save.Armed = true;
                    if (initial)
                    {
                        await setup.Fixture.Service.ConfirmInitialSaveAsync(setup.Fixture.Routes);
                    }
                    else
                    {
                        await setup.Fixture.Service.SaveAsync(source.Token);
                    }
                }
                Assert.That(setup.Fixture.Remote.Writes, Is.Zero);
                Assert.That(setup.Owner.Session.DurableCheckpoint.PendingUpload, Is.Null);
                Assert.That(setup.Fixture.Service.BlocksAccountChange, Is.False);
                Assert.That(setup.Fixture.Service.Capture().Status, Is.EqualTo(State.Unavailable));
                setup.Save.Armed = false;
                await setup.Fixture.Service.CheckAsync();
                if (initial)
                {
                    await setup.Fixture.Service.ConfirmInitialSaveAsync(setup.Fixture.Routes);
                }
                else
                {
                    await setup.Fixture.Service.SaveAsync();
                }
                Assert.That(setup.Fixture.Remote.Writes, Is.EqualTo(1));
                Assert.That(setup.Fixture.Service.Capture().Status, Is.EqualTo(State.Ready));
            }
            finally
            {
                await setup.CloseAsync();
            }
        }

        [Test]
        public async Task Save_WhenPreparedCleanupFails_RetryPreservesNewerDataWithoutSending()
        {
            PreparationFailure setup = await PreparationFailure.CreateAsync(false);
            try
            {
                setup.Save.Armed = true;
                setup.Save.FailCleanup = true;
                await setup.Fixture.Service.SaveAsync();
                Assert.That(setup.Fixture.Service.Capture().Status, Is.EqualTo(State.Recovery));
                Assert.That(setup.Fixture.Service.BlocksAccountChange, Is.True);
                Assert.That(setup.Owner.Session.DurableCheckpoint.PendingUpload.State,
                    Is.EqualTo(PlayerProgressUploadState.Prepared));
                await setup.Fixture.Service.RetryRecoveryAsync();
                Assert.That(setup.Fixture.Service.Capture().Status, Is.EqualTo(State.Recovery));
                setup.Save.Armed = false;
                await setup.SeedAsync(41);
                await setup.Fixture.Service.RetryRecoveryAsync();
                Assert.That(setup.Owner.Session.Read(SampleProgressDefinitions.Results).LastSequence, Is.EqualTo(41));
                Assert.That(setup.Owner.Session.DurableCheckpoint.PendingUpload, Is.Null);
                Assert.That(setup.Fixture.Service.BlocksAccountChange, Is.False);
                Assert.That(setup.Fixture.Remote.Writes, Is.Zero);
                await setup.Fixture.Service.SaveAsync();
                Assert.That(setup.Fixture.Remote.Writes, Is.EqualTo(1));
            }
            finally
            {
                await setup.CloseAsync();
            }
        }

        [TestCase("multiple")]
        [TestCase("different")]
        [TestCase("empty")]
        [TestCase("partial")]
        public async Task Check_WhenRecoveryObservationIsInsufficient_PreservesPending(string scenario)
        {
            await _fixture.LoadAsync();
            await _fixture.Context.SeedAsync(10);
            _fixture.Remote.LoseCompletion = true;
            await _fixture.Service.SaveAsync();
            PlayerProgressPendingUpload pending = _fixture.Context.Owner.Session.DurableCheckpoint.PendingUpload;
            _fixture.Remote.CanRecoverConditionalUpdates = true;
            if (scenario == "multiple")
            {
                _fixture.Remote.Result = new PlayerProgressCloudReadResult(_fixture.Profile,
                    PlayerProgressCloudReadStatus.ObservedCandidates,
                    new[] { _fixture.Remote.Result.Candidates[0], _fixture.CandidateResult().Candidates[0] });
            }
            else if (scenario == "different")
            {
                _fixture.Remote.Result = _fixture.CandidateResult();
            }
            else if (scenario == "empty")
            {
                _fixture.Remote.Result = _fixture.Empty();
            }
            else
            {
                _fixture.Remote.Result = new PlayerProgressCloudReadResult(_fixture.Profile,
                    PlayerProgressCloudReadStatus.Incomplete, Array.Empty<PlayerProgressCloudCandidate>());
            }
            await _fixture.Service.CheckAsync();
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.PendingUpload, Is.SameAs(pending));
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Unknown));
            Assert.That(_fixture.Service.Capture().CanSave, Is.False);
            Assert.That(_fixture.Remote.Writes, Is.EqualTo(1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Check_WhenConditionalCompletionWasLost_PreservesNewerLocalAndRejectsDelayedReplay(bool recreate)
        {
            await _fixture.LoadAsync();
            await _fixture.Context.SeedAsync(10);
            _fixture.Remote.LoseCompletion = true;
            await _fixture.Service.SaveAsync();
            PlayerProgressPendingUpload pending = _fixture.Context.Owner.Session.DurableCheckpoint.PendingUpload;
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Unknown));
            await _fixture.Context.SeedAsync(11);
            if (recreate)
            {
                await _fixture.Service.CloseAsync();
                _fixture.RecreateService();
            }
            _fixture.Remote.CanRecoverConditionalUpdates = true;
            int writes = _fixture.Remote.Writes;
            await _fixture.Service.CheckAsync();
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.PendingUpload, Is.Null);
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.CloudSnapshotId, Is.EqualTo(pending.SnapshotId));
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.IsPending, Is.True);
            Assert.That(_fixture.Sequence, Is.EqualTo(11));
            Assert.That(_fixture.Service.Capture().CanSave, Is.True);
            Assert.That(_fixture.Remote.Writes, Is.EqualTo(writes));
            Assert.That(_fixture.Remote.TryReplayConditional(pending), Is.False);
            _fixture.Remote.LoseCompletion = false;
            await _fixture.Service.SaveAsync();
            Assert.That(_fixture.Remote.Writes, Is.EqualTo(writes + 1));
            Assert.That(_fixture.Remote.TryReplayConditional(pending), Is.False);
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.IsPending, Is.False);
            Assert.That(_fixture.Sequence, Is.EqualTo(11));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Check_WhenCapabilityAbsentOrCreateUncertain_DoesNotClearPending(bool initial)
        {
            if (initial)
            {
                _fixture.Remote.Result = _fixture.Empty();
                await _fixture.Service.CheckAsync();
            }
            else
            {
                await _fixture.LoadAsync();
            }
            await _fixture.Context.SeedAsync(10);
            _fixture.Remote.LoseCompletion = true;
            if (initial)
            {
                await _fixture.Service.ConfirmInitialSaveAsync(_fixture.Routes);
            }
            else
            {
                await _fixture.Service.SaveAsync();
            }
            _fixture.Remote.CanRecoverConditionalUpdates = initial;
            PlayerProgressPendingUpload pending = _fixture.Context.Owner.Session.DurableCheckpoint.PendingUpload;
            await _fixture.Service.CheckAsync();
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.PendingUpload, Is.SameAs(pending));
            Assert.That(_fixture.Service.Capture().CanSave, Is.False);
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Unknown));
            Assert.That(_fixture.Remote.Writes, Is.EqualTo(1));
        }

        [Test]
        public async Task Check_WhenConditionalPersistenceFails_RetryWritesOnlyLocalAndPreservesChanges()
        {
            await _fixture.LoadAsync();
            await _fixture.Context.SeedAsync(10);
            _fixture.Remote.LoseCompletion = true;
            await _fixture.Service.SaveAsync();
            _fixture.Remote.CanRecoverConditionalUpdates = true;
            _fixture.Context.Save.FailWrites = true;
            await _fixture.Service.CheckAsync();
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Recovery));
            Assert.That(_fixture.Service.BlocksAccountChange, Is.True);
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.PendingUpload, Is.Not.Null);
            await _fixture.Service.RetryRecoveryAsync();
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Recovery));
            _fixture.Context.Save.FailWrites = false;
            await _fixture.Context.SeedAsync(11);
            await _fixture.Service.RetryRecoveryAsync();
            Assert.That(_fixture.Service.Capture().CanSave, Is.True);
            Assert.That(_fixture.Service.BlocksAccountChange, Is.False);
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.PendingUpload, Is.Null);
            Assert.That(_fixture.Sequence, Is.EqualTo(11));
            Assert.That(_fixture.Remote.Writes, Is.EqualTo(1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Check_WhenConditionalReadCanceledOrIdentityChanges_PreservesPending(bool canceled)
        {
            await _fixture.LoadAsync();
            await _fixture.Context.SeedAsync(10);
            _fixture.Remote.LoseCompletion = true;
            await _fixture.Service.SaveAsync();
            _fixture.Remote.CanRecoverConditionalUpdates = true;
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                _fixture.Remote.BeforeReadCompletion = () =>
                {
                    if (canceled)
                    {
                        source.Cancel();
                    }
                    else
                    {
                        _fixture.Authentication.CurrentSession = null;
                    }
                };
                await _fixture.Service.CheckAsync(source.Token);
            }
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.PendingUpload, Is.Not.Null);
            Assert.That(_fixture.Service.Capture().CanSave, Is.False);
            Assert.That(_fixture.Sequence, Is.EqualTo(10));
            Assert.That(_fixture.Remote.Writes, Is.EqualTo(1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Save_WhenRejectedBeforeSend_ClearsPendingWithoutLosingNewerLocalData(bool initial)
        {
            if (initial)
            {
                _fixture.Remote.Result = _fixture.Empty();
                await _fixture.Service.CheckAsync();
            }
            else
            {
                await _fixture.LoadAsync();
            }
            await _fixture.Context.SeedAsync(10);
            _fixture.Remote.RejectBeforeSend = true;
            if (initial)
            {
                await _fixture.Service.ConfirmInitialSaveAsync(_fixture.Routes);
            }
            else
            {
                await _fixture.Service.SaveAsync();
            }
            Assert.That(_fixture.Remote.Writes, Is.Zero);
            Assert.That(_fixture.Remote.LastSubmission.TryAcquireSend(out _), Is.False);
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.PendingUpload, Is.Null);
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Unavailable));
            Assert.That(_fixture.Service.BlocksAccountChange, Is.False);
            await _fixture.Context.SeedAsync(11);
            _fixture.Remote.RejectBeforeSend = false;
            await _fixture.Service.CheckAsync();
            if (initial)
            {
                Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Empty));
                await _fixture.Service.ConfirmInitialSaveAsync(_fixture.Routes);
            }
            else
            {
                Assert.That(_fixture.Service.Capture().CanSave, Is.True);
                await _fixture.Service.SaveAsync();
            }
            Assert.That(_fixture.Remote.Writes, Is.EqualTo(1));
            Assert.That(_fixture.Sequence, Is.EqualTo(11));
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.IsPending, Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Save_WhenWriterThrowsBeforeSend_CleansUpEvenWhenCallerCancels(bool canceled)
        {
            await _fixture.LoadAsync();
            await _fixture.Context.SeedAsync(10);
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                _fixture.Remote.BeforeSend = () =>
                {
                    if (canceled)
                    {
                        source.Cancel();
                        source.Token.ThrowIfCancellationRequested();
                    }
                    throw new IOException("Injected pre-send failure.");
                };
                await _fixture.Service.SaveAsync(source.Token);
            }
            Assert.That(_fixture.Remote.Writes, Is.Zero);
            Assert.That(_fixture.Remote.LastSubmission.TryAcquireSend(out _), Is.False);
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.PendingUpload, Is.Null);
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Unavailable));
            Assert.That(_fixture.Sequence, Is.EqualTo(10));
            _fixture.Remote.BeforeSend = null;
            await _fixture.Service.CheckAsync();
            Assert.That(_fixture.Service.Capture().CanSave, Is.True);
            await _fixture.Service.SaveAsync();
            Assert.That(_fixture.Remote.Writes, Is.EqualTo(1));
        }

        [Test]
        public async Task Save_WhenUnsubmittedCleanupFails_RecoveryRetriesOnlyLocalAndPreservesNewerData()
        {
            await _fixture.LoadAsync();
            await _fixture.Context.SeedAsync(10);
            _fixture.Remote.RejectBeforeSend = true;
            _fixture.Remote.BeforeSend = () => _fixture.Context.Save.FailWrites = true;
            await _fixture.Service.SaveAsync();
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Recovery));
            Assert.That(_fixture.Service.BlocksAccountChange, Is.True);
            Assert.That(_fixture.Remote.LastSubmission.TryAcquireSend(out _), Is.False);
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.PendingUpload, Is.Not.Null);
            await _fixture.Service.RetryRecoveryAsync();
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Recovery));
            await _fixture.Service.CheckAsync();
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Recovery));
            Assert.That(_fixture.Remote.Writes, Is.Zero);
            _fixture.Context.Save.FailWrites = false;
            await _fixture.Context.SeedAsync(11);
            await _fixture.Service.RetryRecoveryAsync();
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.PendingUpload, Is.Null);
            Assert.That(_fixture.Sequence, Is.EqualTo(11));
            Assert.That(_fixture.Service.Capture().CanSave, Is.True);
            Assert.That(_fixture.Service.BlocksAccountChange, Is.False);
            Assert.That(_fixture.Remote.Writes, Is.Zero);
            _fixture.Remote.BeforeSend = null;
            _fixture.Remote.RejectBeforeSend = false;
            await _fixture.Service.SaveAsync();
            Assert.That(_fixture.Remote.Writes, Is.EqualTo(1));
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.IsPending, Is.False);
        }

        [Test]
        public async Task Save_WhenNewRevisionArrivesDuringBaselineRead_BlocksOnlyRejectedRevision()
        {
            await _fixture.LoadAsync();
            await _fixture.Context.SeedAsync(12);
            _fixture.Remote.RejectCapacity = true;
            _fixture.Remote.ReadGate = new TaskCompletionSource<bool>();
            int reads = _fixture.Remote.Reads;
            Task saving = _fixture.Service.SaveAsync();
            try
            {
                DateTime deadline = DateTime.UtcNow.AddSeconds(10);
                while (_fixture.Remote.Reads == reads && DateTime.UtcNow < deadline)
                {
                    await Task.Yield();
                }
                Assert.That(_fixture.Remote.Reads, Is.GreaterThan(reads));
                await _fixture.Context.SeedAsync(13);
            }
            finally
            {
                _fixture.Remote.ReadGate.TrySetResult(true);
                await saving;
            }
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.UploadLimit));
            Assert.That(_fixture.Service.Capture().CanSave, Is.True);
            Assert.That(_fixture.Sequence, Is.EqualTo(13));
            Assert.That(_fixture.Remote.Writes, Is.Zero);
            _fixture.Remote.RejectCapacity = false;
            await _fixture.Service.SaveAsync();
            Assert.That(_fixture.Remote.Writes, Is.EqualTo(1));
        }

        [Test]
        public async Task Save_WhenCapacityRejected_KeepsLocalAndBaselineThenAllowsNewRevision()
        {
            await _fixture.LoadAsync();
            await _fixture.Context.SeedAsync(12);
            PlayerProgressCloudReference baseline = _fixture.Context.Owner.Session.DurableCheckpoint.CloudReference;
            _fixture.Remote.RejectCapacity = true;
            await _fixture.Service.SaveAsync();
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.UploadLimit));
            Assert.That(_fixture.Service.Capture().MessageKey, Is.EqualTo("ui.cloud.upload_limit"));
            Assert.That(_fixture.Service.Capture().CanSave, Is.False);
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.PendingUpload, Is.Null);
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.CloudReference, Is.SameAs(baseline));
            Assert.That(_fixture.Sequence, Is.EqualTo(12));
            Assert.That(_fixture.Remote.Writes, Is.Zero);
            await _fixture.Service.SaveAsync();
            Assert.That(_fixture.Remote.Encodes, Is.EqualTo(1));
            await _fixture.Context.SeedAsync(13);
            Assert.That(_fixture.Service.Capture().CanSave, Is.True);
            _fixture.Remote.RejectCapacity = false;
            await _fixture.Service.SaveAsync();
            Assert.That(_fixture.Remote.Writes, Is.EqualTo(1));
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Ready));
        }

        [Test]
        public async Task Save_WhenCapacityFailsAfterSend_PreservesUnknownUpload()
        {
            await _fixture.LoadAsync();
            await _fixture.Context.SeedAsync(12);
            _fixture.Remote.FailCapacityAfterSend = true;
            await _fixture.Service.SaveAsync();
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Unknown));
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.PendingUpload, Is.Not.Null);
            await _fixture.Context.SeedAsync(13);
            Assert.That(_fixture.Service.Capture().CanSave, Is.False);
            await _fixture.Service.SaveAsync();
            Assert.That(_fixture.Remote.Writes, Is.EqualTo(1));
        }

        [Test]
        public async Task Check_WhenCloudReadExceedsCapacity_ChangingLocalCannotUnlockOverwrite()
        {
            await _fixture.LoadAsync();
            _fixture.Remote.Result = new PlayerProgressCloudReadResult(_fixture.Profile,
                PlayerProgressCloudReadStatus.LimitExceeded, Array.Empty<PlayerProgressCloudCandidate>());
            await _fixture.Service.CheckAsync();
            await _fixture.Context.SeedAsync(13);
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.ReadLimit));
            Assert.That(_fixture.Service.Capture().CanSave, Is.False);
            await _fixture.Service.SaveAsync();
            Assert.That(_fixture.Remote.Writes, Is.Zero);
            Assert.That(_fixture.Sequence, Is.EqualTo(13));
        }

        [Test]
        public async Task Save_WhenInitialUploadExceedsCapacity_NewRevisionRetriesVerifiedEmptyCloud()
        {
            _fixture.Remote.Result = _fixture.Empty();
            await _fixture.Service.CheckAsync();
            _fixture.Remote.RejectCapacity = true;
            await _fixture.Service.ConfirmInitialSaveAsync(_fixture.Routes);
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.UploadLimit));
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.PendingUpload, Is.Null);
            await _fixture.Context.SeedAsync(14);
            _fixture.Remote.RejectCapacity = false;
            await _fixture.Service.SaveAsync();
            Assert.That(_fixture.Remote.Writes, Is.EqualTo(1));
            Assert.That(_fixture.Sequence, Is.EqualTo(14));
        }

        [Test]
        public async Task Restart_WhenCloudWasApplied_ReopensAccountLocalAndDoesNotAskForSameCloud()
        {
            await _fixture.LoadAsync();
            await _fixture.Context.SeedAsync(12);
            await _fixture.Service.CloseAsync();
            await _fixture.Context.RestartAsync();
            _fixture.RecreateService();
            Assert.That(_fixture.Sequence, Is.EqualTo(12), "Offline startup must keep later local progress.");
            Assert.That(_fixture.Context.Owner.Session.Profile.StorageKey, Is.EqualTo(_fixture.Profile.StorageKey));
            await _fixture.Service.CheckAsync();
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Ready));
            Assert.That(_fixture.Service.Capture().MessageKey, Is.EqualTo("ui.cloud.local_changes"));
            await _fixture.Service.SaveLocalAsync();
            Assert.That(_fixture.Service.Capture().MessageKey, Is.EqualTo("ui.cloud.local_changes"));
            Assert.That(_fixture.Remote.Writes, Is.Zero);
            Assert.That(_fixture.Routes.Restarts, Is.EqualTo(1));
        }

        [Test]
        public async Task Restart_WhenRemoteChanged_RequiresConsentWithoutReplacingLocal()
        {
            await _fixture.LoadAsync();
            await _fixture.Service.CloseAsync();
            await _fixture.Context.RestartAsync();
            _fixture.RecreateService();
            _fixture.Remote.Result = _fixture.CandidateResult();
            await _fixture.Service.CheckAsync();
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.AwaitingLoad));
            Assert.That(_fixture.Service.Capture().CanSave, Is.False);
            Assert.That(_fixture.Sequence, Is.EqualTo(9));
            Assert.That(_fixture.Remote.Writes, Is.Zero);
        }

        [Test]
        public async Task RequestLoad_WhenAlreadyReady_StillRequiresExplicitConfirmation()
        {
            await _fixture.LoadAsync();
            await _fixture.Context.SeedAsync(15);
            await _fixture.Service.RequestLoadAsync();
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.AwaitingLoad));
            Assert.That(_fixture.Sequence, Is.EqualTo(15));
            Assert.That(_fixture.Service.Capture().CanSave, Is.False);
            await _fixture.Service.ConfirmLoadAsync(_fixture.Routes);
            Assert.That(_fixture.Sequence, Is.EqualTo(9));
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Ready));
        }

        [Test]
        public async Task ConfirmLoad_WhenSelectionWriteFails_RetryCompletesAndRestartKeepsAccount()
        {
            await _fixture.Service.CheckAsync();
            _fixture.Context.Save.FailKeySuffix = "-selected-profile";
            await _fixture.Service.ConfirmLoadAsync(_fixture.Routes);
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Recovery));
            Assert.That(_fixture.Remote.Writes, Is.Zero);
            _fixture.Context.Save.FailKeySuffix = null;
            await _fixture.Service.RetryRecoveryAsync();
            await _fixture.Service.CloseAsync();
            await _fixture.Context.RestartAsync();
            Assert.That(_fixture.Context.Owner.Session.Profile.StorageKey, Is.EqualTo(_fixture.Profile.StorageKey));
            Assert.That(_fixture.Sequence, Is.EqualTo(9));
        }

        [Test]
        public async Task Check_WhenNewDeviceHasDefaults_DoesNotUploadOrApplyCloud()
        {
            await _fixture.Service.CheckAsync();
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.AwaitingLoad));
            Assert.That(_fixture.Sequence, Is.EqualTo(2));
            Assert.That(_fixture.Remote.Writes, Is.Zero);
            Assert.That(_fixture.Routes.Restarts, Is.Zero);
            Assert.That(_fixture.Service.Capture().CanSave, Is.False);
        }

        [Test]
        public async Task Defer_WhenRecreated_PreservesDecisionAndStillAllowsLocalSave()
        {
            await _fixture.Service.CheckAsync();
            await _fixture.Service.DeferAsync();
            await _fixture.Context.SeedAsync(3);
            await _fixture.Service.SaveLocalAsync();
            _fixture.RecreateService();
            await _fixture.Service.CheckAsync();
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Deferred));
            await _fixture.Service.SaveAsync();
            Assert.That(_fixture.Remote.Writes, Is.Zero);
            await _fixture.Service.RequestLoadAsync();
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.AwaitingLoad));
        }

        [Test]
        public async Task ConfirmLoad_WhenAccepted_ReloadsThroughRouteOwnerAndEnablesCloudSave()
        {
            await _fixture.LoadAsync();
            Assert.That(_fixture.Sequence, Is.EqualTo(9));
            Assert.That(_fixture.Routes.Restarts, Is.EqualTo(1));
            Assert.That(_fixture.Service.Capture().CanSave, Is.True);
            Assert.That(_fixture.Context.Owner.Session.Profile.StorageKey, Is.EqualTo(_fixture.Profile.StorageKey));
            Assert.That(_fixture.Remote.Writes, Is.Zero);
        }

        [Test]
        public async Task ConfirmLoad_WhenCloudChanged_RequiresAnotherDecision()
        {
            await _fixture.Service.CheckAsync();
            _fixture.Remote.Result = _fixture.CandidateResult();
            await _fixture.Service.ConfirmLoadAsync(_fixture.Routes);
            Assert.That(_fixture.Sequence, Is.EqualTo(2));
            Assert.That(_fixture.Routes.Restarts, Is.Zero);
            Assert.That(_fixture.Service.Capture().CanSave, Is.False);
        }

        [Test]
        public async Task ConfirmLoad_WhenLocalChanged_DoesNotDiscardNewProgress()
        {
            await _fixture.Service.CheckAsync();
            await _fixture.Context.SeedAsync(4);
            await _fixture.Service.ConfirmLoadAsync(_fixture.Routes);
            Assert.That(_fixture.Sequence, Is.EqualTo(4));
            Assert.That(_fixture.Routes.Restarts, Is.Zero);
        }

        [Test]
        public async Task ConfirmLoad_WhenBackupFails_KeepsOriginalSessionAndData()
        {
            await _fixture.Service.CheckAsync();
            PlayerProgressSession original = _fixture.Context.Owner.Session;
            _fixture.Context.Save.FailWrites = true;
            await _fixture.Service.ConfirmLoadAsync(_fixture.Routes);
            _fixture.Context.Save.FailWrites = false;
            Assert.That(_fixture.Context.Owner.Session, Is.SameAs(original));
            Assert.That(_fixture.Sequence, Is.EqualTo(2));
            Assert.That(_fixture.Service.Capture().CanSave, Is.False);
        }

        [Test]
        public async Task ConfirmLoad_WhenRouteFailsAfterApply_KeepsRecoveryAndRetryDoesNotImportTwice()
        {
            await _fixture.Service.CheckAsync();
            _fixture.Routes.FailAfterReplace = true;
            await _fixture.Service.ConfirmLoadAsync(_fixture.Routes);
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Recovery));
            Assert.That(_fixture.Service.BlocksAccountChange, Is.True);
            Assert.That(_fixture.Service.Capture().CanSave, Is.False);
            long revision = _fixture.Context.Owner.Session.DurableCheckpoint.Revision;
            await _fixture.Service.RetryRecoveryAsync();
            Assert.That(_fixture.Sequence, Is.EqualTo(9));
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.Revision, Is.EqualTo(revision));
            Assert.That(_fixture.Service.Capture().CanSave, Is.True);
        }

        [TestCase(PlayerProgressCloudReadStatus.Timeout)]
        [TestCase(PlayerProgressCloudReadStatus.Incomplete)]
        [TestCase(PlayerProgressCloudReadStatus.InvalidData)]
        [TestCase(PlayerProgressCloudReadStatus.UnsupportedVersion)]
        [TestCase(PlayerProgressCloudReadStatus.StaleSession)]
        [TestCase(PlayerProgressCloudReadStatus.Canceled)]
        public async Task Check_WhenReadFails_NeverTreatsFailureAsEmpty(PlayerProgressCloudReadStatus status)
        {
            _fixture.Remote.Result = new PlayerProgressCloudReadResult(_fixture.Profile, status,
                Array.Empty<PlayerProgressCloudCandidate>());
            await _fixture.Service.CheckAsync();
            await _fixture.Service.ConfirmInitialSaveAsync(_fixture.Routes);
            Assert.That(_fixture.Remote.Writes, Is.Zero);
            Assert.That(_fixture.Sequence, Is.EqualTo(2));
            Assert.That(_fixture.Service.Capture().CanSave, Is.False);
        }

        [Test]
        public async Task Check_WhenMultipleCandidates_BlocksCloudMutation()
        {
            PlayerProgressCloudCandidate first = _fixture.Remote.Result.Candidates[0];
            PlayerProgressCloudCandidate second = _fixture.CandidateResult().Candidates[0];
            _fixture.Remote.Result = new PlayerProgressCloudReadResult(_fixture.Profile,
                PlayerProgressCloudReadStatus.ObservedCandidates, new[] { first, second });
            await _fixture.Service.CheckAsync();
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Conflict));
            await _fixture.Service.SaveAsync();
            Assert.That(_fixture.Remote.Writes, Is.Zero);
        }

        [Test]
        public async Task Check_WhenAccountChangesDuringRead_RejectsLateResult()
        {
            _fixture.Remote.ReadGate = new TaskCompletionSource<bool>();
            Task check = _fixture.Service.CheckAsync();
            _fixture.Authentication.CurrentSession = new PlayerAuthenticationSession("ugs/project", "environment",
                "B", "test.provider");
            _fixture.Remote.ReadGate.SetResult(true);
            await check;
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Guest));
            Assert.That(_fixture.Sequence, Is.EqualTo(2));
            Assert.That(_fixture.Remote.ClosedReads, Is.EqualTo(1));
        }

        [Test]
        public async Task InitialSave_WhenCloudEmpty_RequiresExplicitActionAndKeepsGuestFile()
        {
            byte[] guest = _fixture.Context.ReadProfileFile();
            _fixture.Remote.Result = _fixture.Empty();
            await _fixture.Service.CheckAsync();
            await _fixture.Service.SaveAsync();
            Assert.That(_fixture.Remote.Writes, Is.Zero);
            await _fixture.Service.ConfirmInitialSaveAsync(_fixture.Routes);
            Assert.That(_fixture.Remote.Writes, Is.EqualTo(1));
            Assert.That(_fixture.Service.Capture().CanSave, Is.True);
            CollectionAssert.AreEqual(guest, _fixture.Context.ReadProfileFile());
        }

        [Test]
        public async Task InitialSave_WhenAnotherDeviceCreatedCloudAfterPrompt_DoesNotUpload()
        {
            _fixture.Remote.Result = _fixture.Empty();
            await _fixture.Service.CheckAsync();
            _fixture.Remote.Result = _fixture.CandidateResult();
            await _fixture.Service.ConfirmInitialSaveAsync(_fixture.Routes);
            Assert.That(_fixture.Remote.Writes, Is.Zero);
            Assert.That(_fixture.Sequence, Is.EqualTo(2));
        }

        [Test]
        public async Task Save_WhenUnchanged_DoesNotSendAnotherRequest()
        {
            await _fixture.LoadAsync();
            await _fixture.Service.SaveAsync();
            Assert.That(_fixture.Remote.Writes, Is.Zero);
        }

        [Test]
        public async Task Save_WhenChanged_UsesExactBaseAndAcknowledgesCapturedRevision()
        {
            await _fixture.LoadAsync();
            PlayerProgressCloudReference baseline = _fixture.Context.Owner.Session.DurableCheckpoint.CloudReference;
            await _fixture.Context.SeedAsync(10);
            await _fixture.Service.SaveAsync();
            Assert.That(_fixture.Remote.LastUpload.ExpectedReference, Is.SameAs(baseline));
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.PendingUpload, Is.Null);
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.IsPending, Is.False);
        }

        [TestCase(PlayerProgressCloudWriteStatus.Unknown)]
        [TestCase(PlayerProgressCloudWriteStatus.Conflict)]
        [TestCase(PlayerProgressCloudWriteStatus.Rejected)]
        public async Task Save_WhenUnsettled_NeverReplaysAndLocalCanContinue(PlayerProgressCloudWriteStatus status)
        {
            await _fixture.LoadAsync();
            await _fixture.Context.SeedAsync(10);
            _fixture.Remote.WriteStatus = status;
            await _fixture.Service.SaveAsync();
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.PendingUpload, Is.Not.Null);
            await _fixture.Context.SeedAsync(11);
            await _fixture.Service.SaveLocalAsync();
            await _fixture.Service.CheckAsync();
            await _fixture.Service.SaveAsync();
            Assert.That(_fixture.Remote.Writes, Is.EqualTo(1));
            Assert.That(_fixture.Sequence, Is.EqualTo(11));
            Assert.That(_fixture.Service.Capture().CanSave, Is.False);
        }

        [Test]
        public async Task Save_WhenTwoRequestsOverlap_SubmitsOnce()
        {
            await _fixture.LoadAsync();
            await _fixture.Context.SeedAsync(10);
            _fixture.Remote.WriteGate = new TaskCompletionSource<bool>();
            Task first = _fixture.Service.SaveAsync();
            DateTime deadline = DateTime.UtcNow.AddSeconds(10);
            while (_fixture.Remote.Writes == 0 && DateTime.UtcNow < deadline)
            {
                await Task.Delay(10);
            }
            if (_fixture.Remote.Writes == 0)
            {
                _fixture.Remote.WriteGate.TrySetResult(true);
                Assert.Fail("The admitted save did not reach its writer.");
            }
            await _fixture.Service.SaveAsync();
            _fixture.Remote.WriteGate.SetResult(true);
            await first;
            Assert.That(_fixture.Remote.Writes, Is.EqualTo(1));
        }

        [Test]
        public async Task Save_WhenRemoteBaseChanged_DoesNotOverwriteIt()
        {
            await _fixture.LoadAsync();
            await _fixture.Context.SeedAsync(10);
            _fixture.Remote.Result = _fixture.CandidateResult();
            await _fixture.Service.SaveAsync();
            Assert.That(_fixture.Remote.Writes, Is.Zero);
            Assert.That(_fixture.Sequence, Is.EqualTo(10));
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.AwaitingLoad));
        }

        [Test]
        public async Task Save_WhenAcknowledgmentPersistenceFails_RetryDoesNotResubmitNetworkWrite()
        {
            await _fixture.LoadAsync();
            await _fixture.Context.SeedAsync(10);
            _fixture.Remote.BeforeCompletion = () => _fixture.Context.Save.FailWrites = true;
            await _fixture.Service.SaveAsync();
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Recovery));
            Assert.That(_fixture.Service.BlocksAccountChange, Is.True);
            _fixture.Context.Save.FailWrites = false;
            await _fixture.Service.RetryRecoveryAsync();
            Assert.That(_fixture.Remote.Writes, Is.EqualTo(1));
            Assert.That(_fixture.Service.Capture().CanSave, Is.True);
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.PendingUpload, Is.Null);
        }

        [Test]
        public async Task InitialSave_WhenLocalBelongsToAnotherAccount_DoesNotCopyItIntoNewAccount()
        {
            await _fixture.LoadAsync();
            _fixture.Authentication.CurrentSession = new PlayerAuthenticationSession("ugs/project", "environment",
                "B", "test.provider");
            PlayerProgressProfile other = new PlayerProgressProfile("environment", "ugs/project", "B",
                PlayerProgressProfileKind.Player);
            _fixture.Remote.Profile = other;
            _fixture.Remote.Result = new PlayerProgressCloudReadResult(other,
                PlayerProgressCloudReadStatus.ObservedEmpty, Array.Empty<PlayerProgressCloudCandidate>());
            await _fixture.Service.CheckAsync();
            await _fixture.Service.ConfirmInitialSaveAsync(_fixture.Routes);
            Assert.That(_fixture.Remote.Writes, Is.Zero);
            Assert.That(_fixture.Context.Owner.Session.Profile.SubjectId, Is.EqualTo("A"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Startup_WhenAuthenticationRestored_RechecksCloudWithoutApplyingOrSaving(bool deferred)
        {
            if (deferred)
            {
                await _fixture.Service.CheckAsync();
                await _fixture.Service.DeferAsync();
                _fixture.RecreateService();
            }
            GamePlayerAccountService accounts = new GamePlayerAccountService(_fixture.Authentication,
                () => Task.CompletedTask, () => string.Empty, token => Task.FromResult(true),
                new[] { new GameLoginProviderCatalog.Provider("test.provider", "Test", new[] { "editor" }) }, "editor");
            accounts.ConfigureProgress(_fixture.Service, null);
            accounts.Start();
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            while (accounts.Capture().IsBusy && watch.Elapsed < TimeSpan.FromSeconds(10))
            {
                await Task.Delay(1);
            }
            Assert.That(accounts.Capture().IsBusy, Is.False);
            Assert.That(_fixture.Service.Capture().Status,
                Is.EqualTo(deferred ? State.Deferred : State.AwaitingLoad));
            Assert.That(_fixture.Service.Capture().CanSave, Is.False);
            Assert.That(_fixture.Sequence, Is.EqualTo(2));
            Assert.That(_fixture.Remote.Writes, Is.Zero);
            Assert.That(_fixture.Routes.Restarts, Is.Zero);
            await accounts.ShutdownAsync();
        }

        internal sealed class PreparationFailure
        {
            internal Fixture Fixture;
            internal GamePlayerProgressService Owner;
            internal PreparationSave Save;

            internal static async Task<PreparationFailure> CreateAsync(bool initial, ILogService logging = null)
            {
                PreparationFailure setup = new PreparationFailure();
                GamePlayerProgressCatalog catalog = null;
                setup.Fixture = await Fixture.CreateAsync(value => catalog = value);
                PlayerProgressProfile guest = setup.Fixture.Context.Owner.Session.Profile;
                await setup.Fixture.Service.CloseAsync();
                await setup.Fixture.Context.Owner.ShutdownAsync();
                setup.Save = new PreparationSave(setup.Fixture.Context.Save);
                setup.Owner = new GamePlayerProgressService(catalog, setup.Save, setup.Fixture.Context.Editors);
                await setup.Owner.OpenAsync(guest);
                setup.Fixture.Service = new GamePlayerCloudProgressService(setup.Fixture.Authentication,
                    setup.Fixture.Remote, setup.Fixture.Remote, setup.Owner,
                    new GamePlayerProgressLoadFlow(setup.Owner), setup.Save, logging);
                if (initial)
                {
                    setup.Fixture.Remote.Result = setup.Fixture.Empty();
                    await setup.Fixture.Service.CheckAsync();
                }
                else
                {
                    await setup.Fixture.LoadAsync();
                    await setup.SeedAsync(10);
                }
                // Begin fault injection only after local flush and any initial route import.
                setup.Fixture.Remote.BeforeEncode = () =>
                {
                    setup.Save.Writes = 0;
                    setup.Save.Activated = true;
                };
                return setup;
            }

            internal async Task SeedAsync(long value)
            {
                PlayerProgressDraft draft = Owner.Session.BeginEdit();
                draft.Set(SampleProgressDefinitions.Results, new SampleResultData { LastSequence = value });
                Assert.That((await Owner.CommitAsync(Owner.Session, draft, true)).Success, Is.True);
            }

            internal async Task CloseAsync()
            {
                Save.Armed = false;
                await Fixture.Service.CloseAsync();
                await Owner.ShutdownAsync();
                await Fixture.DisposeAsync();
            }
        }

        internal sealed class PreparationSave : IVersionedSaveService
        {
            private readonly IVersionedSaveService _inner;
            internal bool Activated;
            internal bool Armed;
            internal bool FailCleanup;
            internal int Writes;
            internal Action AfterPrepare;

            internal PreparationSave(IVersionedSaveService inner) => _inner = inner;

            public async Task SaveAsync<TValue>(string key, TValue value, int schemaVersion,
                CancellationToken cancellationToken = default)
            {
                if (Armed && Activated && (++Writes == 2 && AfterPrepare == null || FailCleanup && Writes > 2))
                {
                    throw new IOException("Injected preparation transition failure.");
                }
                await _inner.SaveAsync(key, value, schemaVersion, cancellationToken);
                if (Armed && Activated && Writes == 1)
                {
                    AfterPrepare?.Invoke();
                }
            }

            public Task<VersionedSaveLoadResult<TValue>> TryLoadAsync<TValue>(string key,
                int targetSchemaVersion, CancellationToken cancellationToken = default)
                => _inner.TryLoadAsync<TValue>(key, targetSchemaVersion, cancellationToken);
        }

        internal sealed class Fixture
        {
            internal GamePlayerProgressIntegrationTests.Context Context;
            internal Authentication Authentication = new Authentication();
            internal Remote Remote;
            internal Routes Routes = new Routes();
            internal GamePlayerCloudProgressService Service;
            internal PlayerProgressProfile Profile;
            internal PlayerProgressSnapshot CloudSnapshot;
            internal long Sequence => Context.Owner.Session.Read(SampleProgressDefinitions.Results).LastSequence;

            internal static async Task<Fixture> CreateAsync(Action<GamePlayerProgressCatalog> configure = null)
            {
                Fixture fixture = new Fixture();
                fixture.Context = await GamePlayerProgressIntegrationTests.Context.CreateAsync(
                    rememberSelection: true, configure: configure);
                fixture.Profile = new PlayerProgressProfile("environment", "ugs/project", "A",
                    PlayerProgressProfileKind.Player);
                await fixture.Context.SeedAsync(9);
                fixture.CloudSnapshot = fixture.Context.Owner.Session.DurableCheckpoint.Snapshot;
                await fixture.Context.SeedAsync(2);
                fixture.Remote = new Remote(fixture.Profile);
                fixture.Remote.Result = fixture.CandidateResult();
                fixture.RecreateService();
                return fixture;
            }

            internal void RecreateService(ILogService logging = null)
            {
                Service = new GamePlayerCloudProgressService(Authentication, Remote, Remote, Context.Owner,
                    new GamePlayerProgressLoadFlow(Context.Owner), Context.Save, logging);
            }

            internal PlayerProgressCloudReadResult CandidateResult()
            {
                UnityCloudSaveEnvelopeCodec.Envelope encoded = new UnityCloudSaveEnvelopeCodec(32768).Encode(
                    Profile, CloudSnapshot, Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"),
                    Array.Empty<PlayerProgressCloudReference>(), Array.Empty<PlayerProgressCloudReference>()).Value;
                PlayerProgressCloudReference reference = new PlayerProgressCloudReference(Profile.StorageKey,
                    encoded.CandidateId, encoded.Snapshot.Id, encoded.ContentHash, Guid.NewGuid().ToString("N"));
                return new PlayerProgressCloudReadResult(Profile, PlayerProgressCloudReadStatus.ObservedCandidates,
                    new[] { new PlayerProgressCloudCandidate(reference, encoded.OperationId, encoded.Snapshot,
                        encoded.Parents, encoded.Selections) });
            }

            internal PlayerProgressCloudReadResult Empty() => new PlayerProgressCloudReadResult(Profile,
                PlayerProgressCloudReadStatus.ObservedEmpty, Array.Empty<PlayerProgressCloudCandidate>());

            internal async Task LoadAsync()
            {
                await Service.CheckAsync();
                await Service.ConfirmLoadAsync(Routes);
                Assert.That(Service.Capture().Status, Is.EqualTo(State.Ready));
            }

            internal async Task DisposeAsync()
            {
                Context.Save.FailWrites = false;
                await Service.CloseAsync();
                await Context.DisposeAsync();
            }
        }

        internal sealed class Authentication : IPlayerAuthenticationService, IPlayerAuthenticationSessionRestorer
        {
            public IReadOnlyList<string> ProviderIds => new[] { "test.provider" };
            public PlayerAuthenticationSession CurrentSession { get; set; } =
                new PlayerAuthenticationSession("ugs/project", "environment", "A", "test.provider");
            public bool IsBusy => false;
            public bool RequiresRecovery => false;
            public Task<PlayerAuthenticationResult> RestoreSessionAsync(CancellationToken cancellationToken = default)
                => Task.FromResult(new PlayerAuthenticationResult(PlayerAuthenticationOutcome.SignedIn, CurrentSession));
            public Task<PlayerAuthenticationResult> SignInAsync(string providerId, CancellationToken cancellationToken)
                => Task.FromResult(new PlayerAuthenticationResult(
                    PlayerAuthenticationOutcome.SignedIn, CurrentSession));
            public Task<PlayerAuthenticationResult> SignOutAsync(CancellationToken cancellationToken)
            {
                CurrentSession = null;
                return Task.FromResult(new PlayerAuthenticationResult(PlayerAuthenticationOutcome.SignedOut));
            }
            public Task CloseAsync() => Task.CompletedTask;
        }

        internal sealed class Remote : IPlayerProgressCloudSession, IPlayerProgressCloudWriter
        {
            internal PlayerProgressProfile Profile;
            internal PlayerProgressCloudReadResult Result;
            internal TaskCompletionSource<bool> ReadGate;
            internal TaskCompletionSource<bool> WriteGate;
            internal Action BeforeEncode;
            internal Exception ReadFailure;
            internal Exception WriteFailure;
            internal Action BeforeSend;
            internal bool RejectBeforeSend;
            internal bool CanRecoverConditionalUpdates;
            internal bool LoseCompletion;
            internal PlayerProgressUploadSubmission LastSubmission;
            internal Exception CloseReadFailure;
            internal Exception CloseWriteFailure;
            internal bool CanCaptureRead = true;
            internal bool CanCaptureWrite = true;
            internal bool IsReadCurrent = true;
            internal bool IsWriteCurrent = true;
            internal Action BeforeReadCompletion;
            internal int ClosedWrites;
            internal int Writes;
            internal int Encodes;
            internal bool RejectCapacity;
            internal UnityCloudSaveCapacityOptions WireCapacity = UnityCloudSaveCapacityOptions.Legacy(32768);
            internal bool FailCapacityAfterSend;
            internal int ClosedReads;
            internal int Reads;
            internal PlayerProgressPendingUpload LastUpload;
            internal Action BeforeCompletion;
            internal PlayerProgressCloudWriteStatus WriteStatus = PlayerProgressCloudWriteStatus.Succeeded;
            internal Remote(PlayerProgressProfile profile) => Profile = profile;
            public bool TryCapture(out IPlayerProgressCloudReadOperation operation)
            {
                operation = !CanCaptureRead ? null : CanRecoverConditionalUpdates
                    ? (IPlayerProgressCloudReadOperation)new RecoveryRead(this) : new Read(this);
                return CanCaptureRead;
            }
            public bool TryCaptureWrite(out IPlayerProgressCloudWriteOperation operation)
            {
                operation = CanCaptureWrite ? new Write(this) : null;
                return CanCaptureWrite;
            }
            public Task StopAndDrainAsync() => Task.CompletedTask;
            public void Resume() { }
            public Task CloseAsync() => Task.CompletedTask;

            internal bool TryReplayConditional(PlayerProgressPendingUpload upload)
            {
                if (upload.ExpectedReference == null || Result.Candidates.Count != 1 ||
                    !GamePlayerCloudProgressService.SameReference(
                        upload.ExpectedReference, Result.Candidates[0].Reference))
                {
                    return false;
                }
                UnityCloudSaveEnvelopeCodec.Envelope decoded = new UnityCloudSaveEnvelopeCodec(WireCapacity)
                    .Decode(Profile, "player_progress_candidate_v1_" + upload.CandidateId,
                        System.Text.Encoding.UTF8.GetString(upload.CopyEnvelope())).Value;
                PlayerProgressCloudReference reference = new PlayerProgressCloudReference(Profile.StorageKey,
                    upload.CandidateId, upload.SnapshotId, upload.ContentHash, Guid.NewGuid().ToString("N"));
                Result = new PlayerProgressCloudReadResult(Profile, PlayerProgressCloudReadStatus.ObservedCandidates,
                    new[] { new PlayerProgressCloudCandidate(reference, upload.OperationId, decoded.Snapshot,
                        decoded.Parents, decoded.Selections) });
                return true;
            }

            private sealed class RecoveryRead : IPlayerProgressConditionalUpdateRecoveryOperation
            {
                private readonly Read _read;
                private PlayerProgressCloudReadResult _result;
                internal RecoveryRead(Remote owner)
                {
                    _read = new Read(owner);
                }
                public PlayerProgressProfile Profile => _read.Profile;
                public bool IsCurrent => _read.IsCurrent;
                public async Task<PlayerProgressCloudReadResult> ReadAsync(CancellationToken cancellationToken)
                {
                    _result = await _read.ReadAsync(cancellationToken);
                    return _result;
                }
                public Task CloseAsync() => _read.CloseAsync();
                public bool TryVerifyConditionalUpdate(PlayerProgressPendingUpload upload,
                    PlayerProgressCloudReadResult observation, out PlayerProgressConditionalUpdateProof proof)
                {
                    proof = null;
                    if (!IsCurrent || !ReferenceEquals(observation, _result) || upload.ExpectedReference == null ||
                        observation.Status != PlayerProgressCloudReadStatus.ObservedCandidates ||
                        observation.Candidates.Count != 1)
                    {
                        return false;
                    }
                    PlayerProgressCloudCandidate candidate = observation.Candidates[0];
                    if (candidate.OperationId != upload.OperationId ||
                        candidate.Reference.ContentHash != upload.ContentHash ||
                        candidate.Reference.SnapshotId != upload.SnapshotId ||
                        candidate.Reference.WriteLock == upload.ExpectedReference.WriteLock ||
                        candidate.Parents.Count != 1 || !GamePlayerCloudProgressService.SameReference(
                            candidate.Parents[0], upload.ExpectedReference))
                    {
                        return false;
                    }
                    proof = new PlayerProgressConditionalUpdateProof(
                        upload.OperationId, upload.ExpectedReference, candidate.Reference);
                    return true;
                }
            }

            private sealed class Read : IPlayerProgressCloudReadOperation
            {
                private readonly Remote _owner;
                internal Read(Remote owner) => _owner = owner;
                public PlayerProgressProfile Profile => _owner.Profile;
                public bool IsCurrent => _owner.IsReadCurrent;
                public async Task<PlayerProgressCloudReadResult> ReadAsync(CancellationToken cancellationToken)
                {
                    _owner.Reads++;
                    if (_owner.ReadGate != null)
                    {
                        await _owner.ReadGate.Task;
                    }
                    _owner.BeforeReadCompletion?.Invoke();
                    if (_owner.ReadFailure != null)
                    {
                        throw _owner.ReadFailure;
                    }
                    return _owner.Result;
                }
                public Task CloseAsync()
                {
                    _owner.ClosedReads++;
                    if (_owner.CloseReadFailure != null)
                    {
                        throw _owner.CloseReadFailure;
                    }
                    return Task.CompletedTask;
                }
            }

            private sealed class Write : IPlayerProgressCloudWriteOperation
            {
                private readonly Remote _owner;
                private UnityCloudSaveEnvelopeCodec.Envelope _envelope;
                internal Write(Remote owner) => _owner = owner;
                public PlayerProgressProfile Profile => _owner.Profile;
                public bool IsCurrent => _owner.IsWriteCurrent;
                public byte[] Encode(PlayerProgressSnapshot snapshot, string candidateId, string operationId,
                    PlayerProgressCloudReference expectedReference)
                {
                    _owner.BeforeEncode?.Invoke();
                    _owner.Encodes++;
                    if (_owner.RejectCapacity)
                    {
                        throw new PlayerProgressCapacityExceededException(PlayerProgressCapacityKind.CloudEnvelope, 1);
                    }
                    _envelope = new UnityCloudSaveEnvelopeCodec(_owner.WireCapacity).Encode(
                        Profile, snapshot, candidateId,
                        operationId, expectedReference == null ? Array.Empty<PlayerProgressCloudReference>() :
                            new[] { expectedReference }, Array.Empty<PlayerProgressCloudReference>()).Value;
                    return _envelope.CopyBytes();
                }
                public async Task<PlayerProgressCloudWriteResult> WriteAsync(PlayerProgressUploadSubmission submission,
                    CancellationToken cancellationToken)
                {
                    _owner.LastSubmission = submission;
                    _owner.BeforeSend?.Invoke();
                    if (_owner.RejectBeforeSend)
                    {
                        return new PlayerProgressCloudWriteResult(PlayerProgressCloudWriteStatus.Rejected);
                    }
                    Assert.That(submission.TryAcquireSend(out PlayerProgressPendingUpload upload), Is.True);
                    _owner.LastUpload = upload;
                    _owner.Writes++;
                    if (_owner.WriteFailure != null)
                    {
                        throw _owner.WriteFailure;
                    }
                    if (_owner.FailCapacityAfterSend)
                    {
                        throw new PlayerProgressCapacityExceededException(PlayerProgressCapacityKind.CloudRequest, 1);
                    }
                    if (_owner.WriteGate != null)
                    {
                        await _owner.WriteGate.Task;
                    }
                    if (_owner.WriteStatus != PlayerProgressCloudWriteStatus.Succeeded)
                    {
                        return new PlayerProgressCloudWriteResult(_owner.WriteStatus);
                    }
                    if (upload.ExpectedReference != null)
                    {
                        if (!_owner.TryReplayConditional(upload))
                        {
                            return new PlayerProgressCloudWriteResult(PlayerProgressCloudWriteStatus.Conflict);
                        }
                        _owner.BeforeCompletion?.Invoke();
                        return _owner.LoseCompletion
                            ? new PlayerProgressCloudWriteResult(PlayerProgressCloudWriteStatus.Unknown)
                            : new PlayerProgressCloudWriteResult(PlayerProgressCloudWriteStatus.Succeeded,
                                _owner.Result.Candidates[0].Reference);
                    }
                    PlayerProgressCloudReference reference = new PlayerProgressCloudReference(Profile.StorageKey,
                        upload.CandidateId, upload.SnapshotId, upload.ContentHash, Guid.NewGuid().ToString("N"));
                    _owner.Result = new PlayerProgressCloudReadResult(Profile,
                        PlayerProgressCloudReadStatus.ObservedCandidates, new[] { new PlayerProgressCloudCandidate(
                            reference, upload.OperationId, _envelope.Snapshot,
                            _envelope.Parents, _envelope.Selections) });
                    _owner.BeforeCompletion?.Invoke();
                    return _owner.LoseCompletion
                        ? new PlayerProgressCloudWriteResult(PlayerProgressCloudWriteStatus.Unknown)
                        : new PlayerProgressCloudWriteResult(PlayerProgressCloudWriteStatus.Succeeded, reference);
                }
                public Task CloseAsync()
                {
                    _owner.ClosedWrites++;
                    if (_owner.CloseWriteFailure != null)
                    {
                        throw _owner.CloseWriteFailure;
                    }
                    return Task.CompletedTask;
                }
            }
        }

        internal sealed class Routes : IApplicationRouteRestart
        {
            private Func<CancellationToken, UniTask> _replace;
            internal int Restarts;
            internal bool FailAfterReplace;
            internal Exception FailureAfterReplace;
            public bool IsRestartPending { get; private set; }
            public async UniTask RestartAsync(Func<CancellationToken, UniTask> prepare,
                Func<CancellationToken, UniTask> replaceSession, CancellationToken cancellationToken)
            {
                Restarts++;
                await prepare(cancellationToken);
                _replace = replaceSession;
                IsRestartPending = true;
                await replaceSession(CancellationToken.None);
                if (FailureAfterReplace != null)
                {
                    throw FailureAfterReplace;
                }
                if (FailAfterReplace)
                {
                    FailAfterReplace = false;
                    throw new InvalidOperationException("Injected initial route failure.");
                }
                IsRestartPending = false;
            }
            public async UniTask RetryRestartAsync(CancellationToken cancellationToken)
            {
                await _replace(cancellationToken);
                IsRestartPending = false;
            }
        }
    }
}
