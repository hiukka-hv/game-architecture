using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Game.Gameplay;
using Game.Debugging;
using NUnit.Framework;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.Save;

namespace Game.Tests.Gameplay
{
    [NUnit.Framework.Property("UnityArchitect.NUnitContract", "ContextFree")]
    public sealed class MissionRewardedAdClaimServiceTests
    {
        [Test]
        public async Task DebugWrite_WhenSaved_UpdatesLiveAndReloadedRewardsAndRejectsOldDraft()
        {
            RecordingVersionedSaveService save = new RecordingVersionedSaveService();
            MissionRewardRepository owner = new MissionRewardRepository(save);
            DebugDataSnapshot baseline = await owner.ReadDebugDataAsync(CancellationToken.None);
            DebugDataSnapshot changed = await WriteRewardAsync(owner,
                baseline, "CoinBalance", "75", CancellationToken.None);
            Assert.That(await owner.GetCoinBalanceAsync(), Is.EqualTo(75));
            MissionRewardRepository reloaded = new MissionRewardRepository(save);
            Assert.That(await reloaded.GetCoinBalanceAsync(), Is.EqualTo(75));
            Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await WriteRewardAsync(owner, baseline, "CoinBalance", "99", CancellationToken.None));
            await WriteRewardAsync(owner, changed, "LastClaimedSequence", "3", CancellationToken.None);
            Assert.That(await owner.IsClaimedAsync(3), Is.True);
            DebugDataSnapshot claimState = await owner.ReadDebugDataAsync(CancellationToken.None);
            await WriteRewardAsync(owner, claimState, "LastClaimedSequence", "0", CancellationToken.None);
            Assert.That(await owner.IsClaimedAsync(3), Is.False);
            Assert.That(await owner.CommitAsync(3, 25), Is.EqualTo(100));
        }

        [Test]
        public async Task DebugWrite_WhenInvalidOrStorageFails_KeepsLiveDataAndAllowsRetry()
        {
            RecordingVersionedSaveService save = new RecordingVersionedSaveService();
            MissionRewardRepository owner = new MissionRewardRepository(save);
            DebugDataSnapshot baseline = await owner.ReadDebugDataAsync(CancellationToken.None);
            Assert.ThrowsAsync<ArgumentException>(async () =>
                await WriteRewardAsync(owner, baseline, "CoinBalance", "-1", CancellationToken.None));
            save.FailSave = true;
            DebugDataApplyResult failed = await owner.WriteDebugDataAsync(
                baseline, new MissionRewardData { CoinBalance = 80 }, true, CancellationToken.None);
            Assert.That(failed.RuntimeApplied, Is.False);
            Assert.That(failed.PersistenceRequested, Is.True);
            Assert.That(failed.Persisted, Is.Null);
            Assert.That(await owner.GetCoinBalanceAsync(), Is.Zero);
            Assert.That(save.SaveCount, Is.Zero);
            save.FailSave = false;
            await WriteRewardAsync(owner, baseline, "CoinBalance", "80", CancellationToken.None);
            Assert.That(await owner.GetCoinBalanceAsync(), Is.EqualTo(80));
        }

        [Test]
        public async Task DebugWrite_WhenCanceled_DoesNotPersistOrChangeLiveData()
        {
            RecordingVersionedSaveService save = new RecordingVersionedSaveService();
            MissionRewardRepository owner = new MissionRewardRepository(save);
            DebugDataSnapshot baseline = await owner.ReadDebugDataAsync(CancellationToken.None);
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                cancellation.Cancel();
                try
                {
                    await WriteRewardAsync(owner, baseline, "CoinBalance", "80", cancellation.Token);
                    Assert.Fail("Canceled data write must not succeed.");
                }
                catch (OperationCanceledException)
                {
                }
            }
            Assert.That(save.SaveCount, Is.Zero);
            Assert.That(await owner.GetCoinBalanceAsync(), Is.Zero);
        }

        [Test]
        public async Task DebugWrite_WhenBestResultEdited_NextResultUsesNewLiveValues()
        {
            LegacyMissionResultSaveService save = new LegacyMissionResultSaveService(12f);
            MissionResultRepository owner = new MissionResultRepository(save);
            DebugDataSnapshot baseline = await owner.ReadDebugDataAsync(CancellationToken.None);
            DebugDataSnapshot changed = (await owner.WriteDebugDataAsync(
                baseline, baseline.WithValue("BestRemainingSeconds", "42").Document.ToValue<MissionResultData>(),
                true, CancellationToken.None)).Snapshot;
            await owner.WriteDebugDataAsync(changed,
                changed.WithValue("LastSequence", "10").Document.ToValue<MissionResultData>(),
                true, CancellationToken.None);
            MissionResult next = await owner.RecordAsync(Snapshot(7f));
            Assert.That(next.Sequence, Is.EqualTo(11));
            Assert.That(next.BestRemainingSeconds, Is.EqualTo(42f));
            Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await owner.WriteDebugDataAsync(changed,
                    changed.WithValue("LastSequence", "1").Document.ToValue<MissionResultData>(),
                    true, CancellationToken.None));
        }

        [Test]
        public async Task ClaimAsync_WhenRewardIsEarned_CommitsExactlyOnce()
        {
            var advertising = new RecordingAdvertisingService();
            var save = new RecordingVersionedSaveService();
            MissionRewardedAdClaimService claims = CreateService(
                advertising,
                save);
            MissionResult missionResult = Result(1L);

            MissionRewardClaimResult first =
                await claims.ClaimAsync(missionResult);
            MissionRewardClaimResult second =
                await claims.ClaimAsync(missionResult);

            Assert.That(
                first.Outcome,
                Is.EqualTo(MissionRewardClaimResult.OutcomeKind.Rewarded));
            Assert.That(first.CoinBalance, Is.EqualTo(25));
            Assert.That(
                second.Outcome,
                Is.EqualTo(
                    MissionRewardClaimResult.OutcomeKind.AlreadyClaimed));
            Assert.That(second.CoinBalance, Is.EqualTo(25));
            Assert.That(advertising.ShowCalls, Is.EqualTo(1));
            Assert.That(save.SaveCount, Is.EqualTo(1));
        }

        [Test]
        [Timeout(5000)]
        public async Task ClaimAsync_WhenRequestsOverlap_ShowsAndCommitsOnce()
        {
            var advertising = new RecordingAdvertisingService
            {
                HoldShow = true,
            };
            var save = new RecordingVersionedSaveService();
            MissionRewardedAdClaimService claims = CreateService(
                advertising,
                save);
            MissionResult missionResult = Result(1L);

            Task<MissionRewardClaimResult> first =
                claims.ClaimAsync(missionResult);
            await advertising.ShowStarted.Task;
            Task<MissionRewardClaimResult> second =
                claims.ClaimAsync(missionResult);
            advertising.CompleteShow(AdvertisingShowStatus.RewardEarned);

            MissionRewardClaimResult[] results =
                await Task.WhenAll(first, second);

            Assert.That(
                results,
                Has.Exactly(1).Matches<MissionRewardClaimResult>(value =>
                    value.Outcome ==
                    MissionRewardClaimResult.OutcomeKind.Rewarded));
            Assert.That(
                results,
                Has.Exactly(1).Matches<MissionRewardClaimResult>(value =>
                    value.Outcome ==
                    MissionRewardClaimResult.OutcomeKind.AlreadyClaimed));
            Assert.That(advertising.ShowCalls, Is.EqualTo(1));
            Assert.That(save.SaveCount, Is.EqualTo(1));
        }

        [TestCase(
            AdvertisingShowStatus.Completed,
            (int)MissionRewardClaimResult.OutcomeKind.NotEarned)]
        [TestCase(
            AdvertisingShowStatus.Skipped,
            (int)MissionRewardClaimResult.OutcomeKind.NotEarned)]
        [TestCase(
            AdvertisingShowStatus.NotReady,
            (int)MissionRewardClaimResult.OutcomeKind.Unavailable)]
        [TestCase(
            AdvertisingShowStatus.Failed,
            (int)MissionRewardClaimResult.OutcomeKind.Failed)]
        public async Task ClaimAsync_WhenRewardIsNotEarned_DoesNotCommit(
            AdvertisingShowStatus showStatus,
            int expectedOutcomeValue)
        {
            var advertising = new RecordingAdvertisingService
            {
                ShowStatus = showStatus,
            };
            var save = new RecordingVersionedSaveService();
            MissionRewardedAdClaimService claims = CreateService(
                advertising,
                save);

            MissionRewardClaimResult result =
                await claims.ClaimAsync(Result(1L));

            Assert.That(
                result.Outcome,
                Is.EqualTo(
                    (MissionRewardClaimResult.OutcomeKind)
                    expectedOutcomeValue));
            Assert.That(result.CoinBalance, Is.Zero);
            Assert.That(result.CanClaim, Is.True);
            Assert.That(save.SaveCount, Is.Zero);
        }

        [Test]
        public async Task ClaimAsync_WhenAccessIsBlocked_DoesNotShowOrCommit()
        {
            var advertising = new RecordingAdvertisingService
            {
                AccessAllowed = false,
            };
            var save = new RecordingVersionedSaveService();
            MissionRewardedAdClaimService claims = CreateService(
                advertising,
                save);

            MissionRewardClaimResult result =
                await claims.ClaimAsync(Result(1L));

            Assert.That(
                result.Outcome,
                Is.EqualTo(
                    MissionRewardClaimResult.OutcomeKind.Unavailable));
            Assert.That(result.Detail, Is.EqualTo("test access blocked"));
            Assert.That(advertising.ShowCalls, Is.Zero);
            Assert.That(save.SaveCount, Is.Zero);
        }

        [Test]
        public async Task ClaimAsync_WhenAlreadyCancelled_DoesNotShowOrCommit()
        {
            var advertising = new RecordingAdvertisingService();
            var save = new RecordingVersionedSaveService();
            MissionRewardedAdClaimService claims = CreateService(
                advertising,
                save);
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();

            OperationCanceledException captured = null;
            try
            {
                await claims.ClaimAsync(
                    Result(1L),
                    cancellation.Token);
                Assert.Fail("The cancelled claim should not complete.");
            }
            catch (OperationCanceledException exception)
            {
                captured = exception;
            }

            Assert.That(captured, Is.Not.Null);
            Assert.That(captured.CancellationToken, Is.EqualTo(
                cancellation.Token));
            Assert.That(advertising.ShowCalls, Is.Zero);
            Assert.That(save.SaveCount, Is.Zero);
        }

        [Test]
        [Timeout(5000)]
        public async Task ClaimAsync_WhenCallerCancelsAfterShowStarts_OwnsCommit()
        {
            var advertising = new RecordingAdvertisingService
            {
                HoldShow = true,
            };
            var save = new RecordingVersionedSaveService();
            MissionRewardedAdClaimService claims = CreateService(
                advertising,
                save);
            using var cancellation = new CancellationTokenSource();

            Task<MissionRewardClaimResult> operation =
                claims.ClaimAsync(Result(1L), cancellation.Token);
            await advertising.ShowStarted.Task;
            cancellation.Cancel();
            advertising.CompleteShow(AdvertisingShowStatus.RewardEarned);
            MissionRewardClaimResult result = await operation;

            Assert.That(
                result.Outcome,
                Is.EqualTo(MissionRewardClaimResult.OutcomeKind.Rewarded));
            Assert.That(result.CoinBalance, Is.EqualTo(25));
            Assert.That(save.SaveCount, Is.EqualTo(1));
        }

        [Test]
        [Timeout(5000)]
        public async Task GetStateAsync_WhenClaimIsActive_ReturnsCommittedState()
        {
            var advertising = new RecordingAdvertisingService
            {
                HoldShow = true,
            };
            var save = new RecordingVersionedSaveService();
            MissionRewardedAdClaimService claims = CreateService(
                advertising,
                save);
            MissionResult missionResult = Result(1L);

            Task<MissionRewardClaimResult> claim =
                claims.ClaimAsync(missionResult);
            await advertising.ShowStarted.Task;
            Task<MissionRewardClaimResult> state =
                claims.GetStateAsync(missionResult);

            Assert.That(state.IsCompleted, Is.False);
            advertising.CompleteShow(AdvertisingShowStatus.RewardEarned);
            await claim;
            MissionRewardClaimResult result = await state;

            Assert.That(
                result.Outcome,
                Is.EqualTo(
                    MissionRewardClaimResult.OutcomeKind.AlreadyClaimed));
            Assert.That(result.CoinBalance, Is.EqualTo(25));
        }

        [Test]
        public async Task GetStateAsync_WhenRepositoryReloads_RemainsClaimed()
        {
            var save = new RecordingVersionedSaveService();
            var firstAdvertising = new RecordingAdvertisingService();
            MissionRewardedAdClaimService first = CreateService(
                firstAdvertising,
                save);
            MissionResult missionResult = Result(1L);
            await first.ClaimAsync(missionResult);

            var secondAdvertising = new RecordingAdvertisingService();
            MissionRewardedAdClaimService second = CreateService(
                secondAdvertising,
                save);
            MissionRewardClaimResult restored =
                await second.GetStateAsync(missionResult);
            MissionRewardClaimResult repeated =
                await second.ClaimAsync(missionResult);

            Assert.That(
                restored.Outcome,
                Is.EqualTo(
                    MissionRewardClaimResult.OutcomeKind.AlreadyClaimed));
            Assert.That(restored.CoinBalance, Is.EqualTo(25));
            Assert.That(
                repeated.Outcome,
                Is.EqualTo(
                    MissionRewardClaimResult.OutcomeKind.AlreadyClaimed));
            Assert.That(secondAdvertising.ShowCalls, Is.Zero);
            Assert.That(save.SaveCount, Is.EqualTo(1));
        }

        [Test]
        public async Task RecordAsync_WhenLegacyDataHasNoSequence_StartsAtOne()
        {
            var save = new LegacyMissionResultSaveService(12f);
            var repository = new MissionResultRepository(save);

            MissionResult result = await repository.RecordAsync(
                Snapshot(7f));

            Assert.That(result.Sequence, Is.EqualTo(1L));
            Assert.That(result.BestRemainingSeconds, Is.EqualTo(12f));
            Assert.That(save.LastSavedSequence, Is.EqualTo(1L));
            Assert.That(save.LastKey, Is.EqualTo("gameplay_mission_best"));
        }

        [Test]
        public async Task RuntimeApply_WhenNotPersisted_ChangesClaimStateWithoutWritingStorage()
        {
            RecordingVersionedSaveService save = new RecordingVersionedSaveService();
            MissionRewardRepository owner = new MissionRewardRepository(save);
            MissionRewardedAdClaimService claims = new MissionRewardedAdClaimService(
                new RecordingAdvertisingService(), owner, "reward", 25);
            int changes = 0;
            Action observer = () => changes++;
            claims.DataChanged += observer;
            DebugDataSnapshot baseline = await owner.ReadDebugDataAsync(CancellationToken.None);
            await WriteRewardAsync(owner, baseline, "CoinBalance", "1000", CancellationToken.None, false);
            Assert.That(save.SaveCount, Is.Zero);
            Assert.That((await claims.GetStateAsync(Result(1))).CoinBalance, Is.EqualTo(1000));
            Assert.That(changes, Is.EqualTo(1));
            Assert.That(await new MissionRewardRepository(save).GetCoinBalanceAsync(), Is.Zero);
            claims.DataChanged -= observer;
            Assert.That(await owner.CommitAsync(1, 25), Is.EqualTo(1025));
            Assert.That(changes, Is.EqualTo(1));
        }

        [Test]
        public async Task RuntimeApply_WhenGameCommitsAfterRead_RejectsConflictingDraft()
        {
            RecordingVersionedSaveService save = new RecordingVersionedSaveService();
            MissionRewardRepository owner = new MissionRewardRepository(save);
            DebugDataSnapshot baseline = await owner.ReadDebugDataAsync(CancellationToken.None);
            await owner.CommitAsync(1, 25);
            Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await WriteRewardAsync(owner, baseline, "CoinBalance", "1000", CancellationToken.None, false));
            Assert.That(await owner.GetCoinBalanceAsync(), Is.EqualTo(25));
        }

        [Test]
        public async Task RuntimeApply_WhenWholeDraftInvalid_DoesNotPartiallyApply()
        {
            RecordingVersionedSaveService save = new RecordingVersionedSaveService();
            MissionRewardRepository owner = new MissionRewardRepository(save);
            DebugDataSnapshot baseline = await owner.ReadDebugDataAsync(CancellationToken.None);
            RuntimeDebugDataEditor<MissionRewardData> editor = new RuntimeDebugDataEditor<MissionRewardData>(
                "gameplay_mission_rewards", owner.ReadDebugDataAsync, owner.WriteDebugDataAsync,
                () => DebugDataCapabilities.Apply | DebugDataCapabilities.Save);
            DebugDataSnapshot draft = baseline.WithValue("CoinBalance", "500")
                .WithValue("LastClaimedSequence", "-1");
            Assert.ThrowsAsync<ArgumentException>(async () =>
                await editor.WriteAsync(baseline, draft, false, CancellationToken.None));
            Assert.That(await owner.GetCoinBalanceAsync(), Is.Zero);
            Assert.That(save.SaveCount, Is.Zero);
        }

        private static async Task<DebugDataSnapshot> WriteRewardAsync(
            MissionRewardRepository owner, DebugDataSnapshot baseline, string field, string value,
            CancellationToken token, bool persist = true)
        {
            RuntimeDebugDataEditor<MissionRewardData> editor = new RuntimeDebugDataEditor<MissionRewardData>(
                "gameplay_mission_rewards", owner.ReadDebugDataAsync, owner.WriteDebugDataAsync,
                () => DebugDataCapabilities.Apply | DebugDataCapabilities.Save);
            DebugDataApplyResult result = await editor.WriteAsync(
                baseline, baseline.WithValue(field, value), persist, token);
            Assert.That(result.RuntimeApplied, Is.True);
            return result.Snapshot;
        }

        private static MissionRewardedAdClaimService CreateService(
            RecordingAdvertisingService advertising,
            RecordingVersionedSaveService save)
        {
            return new MissionRewardedAdClaimService(
                advertising,
                new MissionRewardRepository(save),
                "reward",
                25);
        }

        private static MissionResult Result(long sequence)
        {
            return new MissionResult(sequence, Snapshot(7f), 7f);
        }

        private static MissionSnapshot Snapshot(float remainingSeconds)
        {
            return new MissionSnapshot(
                8,
                8,
                remainingSeconds,
                false,
                true,
                true);
        }

        private sealed class RecordingAdvertisingService :
            IAdvertisingService
        {
            private readonly TaskCompletionSource<AdvertisingShowStatus>
                _showCompletion =
                    new TaskCompletionSource<AdvertisingShowStatus>(
                        TaskCreationOptions.RunContinuationsAsynchronously);

            public bool AccessAllowed { get; set; } = true;
            public bool HoldShow { get; set; }
            public AdvertisingShowStatus ShowStatus { get; set; } =
                AdvertisingShowStatus.RewardEarned;
            public int ShowCalls { get; private set; }
            public TaskCompletionSource<bool> ShowStarted { get; } =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            public AdvertisingServiceSnapshot Current => null;

            public event Action<AdvertisingServiceSnapshot> Changed
            {
                add { }
                remove { }
            }

            public event Action<AdvertisingShowResult> ShowCompleted
            {
                add { }
                remove { }
            }

            public event Action<AdvertisingImpression> ImpressionRecorded
            {
                add { }
                remove { }
            }

            public event Action<AdvertisingClick> ClickRecorded
            {
                add { }
                remove { }
            }

            public event Action<AdvertisingRevenue> RevenuePaid
            {
                add { }
                remove { }
            }

            public event Action<AdvertisingFailure> FailureReported
            {
                add { }
                remove { }
            }

            public Task InitializeAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            }

            public AdvertisingAccessDecision CanShow(string placementId)
            {
                return AccessAllowed
                    ? AdvertisingAccessDecision.Allow()
                    : AdvertisingAccessDecision.Block(
                        "test access blocked");
            }

            public bool IsRemoved(string placementId) => false;

            public void SetRemoved(string placementId, bool removed)
            {
            }

            public Task<AdvertisingOperationResult> PreloadAsync(
                string placementId,
                CancellationToken cancellationToken = default)
            {
                return OperationAsync(placementId, cancellationToken);
            }

            public async Task<AdvertisingShowResult> ShowAsync(
                string placementId,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ShowCalls++;
                ShowStarted.TrySetResult(true);
                AdvertisingShowStatus status = HoldShow
                    ? await _showCompletion.Task
                    : ShowStatus;
                return new AdvertisingShowResult(
                    "test-request",
                    placementId,
                    status,
                    status.ToString());
            }

            public Task<AdvertisingOperationResult> ShowDisplayAsync(
                string placementId,
                CancellationToken cancellationToken = default)
            {
                return OperationAsync(placementId, cancellationToken);
            }

            public Task<AdvertisingOperationResult> SetDisplayVisibleAsync(
                string placementId,
                bool visible,
                CancellationToken cancellationToken = default)
            {
                return OperationAsync(placementId, cancellationToken);
            }

            public Task<AdvertisingOperationResult> UpdateNativeOverlayAsync(
                AdvertisingNativeOverlayRequest request,
                CancellationToken cancellationToken = default)
            {
                return OperationAsync(
                    request.PlacementId,
                    cancellationToken);
            }

            public Task<AdvertisingOperationResult> DestroyDisplayAsync(
                string placementId,
                CancellationToken cancellationToken = default)
            {
                return OperationAsync(placementId, cancellationToken);
            }

            public void CompleteShow(AdvertisingShowStatus status)
            {
                _showCompletion.TrySetResult(status);
            }

            private static Task<AdvertisingOperationResult> OperationAsync(
                string placementId,
                CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(
                    new AdvertisingOperationResult(
                        placementId,
                        AdvertisingOperationStatus.Completed));
            }
        }

        private sealed class RecordingVersionedSaveService :
            IVersionedSaveService
        {
            private object _value;

            public int SaveCount { get; private set; }
            public bool FailSave { get; set; }

            public Task SaveAsync<TValue>(
                string key,
                TValue value,
                int schemaVersion,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Assert.That(key, Is.EqualTo("gameplay_mission_rewards"));
                Assert.That(schemaVersion, Is.EqualTo(1));
                if (FailSave)
                {
                    throw new InvalidOperationException("Simulated storage failure.");
                }
                _value = value;
                SaveCount++;
                return Task.CompletedTask;
            }

            public Task<VersionedSaveLoadResult<TValue>> TryLoadAsync<TValue>(
                string key,
                int targetSchemaVersion,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Assert.That(key, Is.EqualTo("gameplay_mission_rewards"));
                VersionedSaveLoadStatus status = _value == null
                    ? VersionedSaveLoadStatus.NotFound
                    : VersionedSaveLoadStatus.Succeeded;
                TValue value = _value == null
                    ? default
                    : (TValue)_value;
                return Task.FromResult(
                    CreateLoadResult(
                        status,
                        value,
                        targetSchemaVersion));
            }

            private static VersionedSaveLoadResult<TValue>
                CreateLoadResult<TValue>(
                    VersionedSaveLoadStatus status,
                    TValue value,
                    int schemaVersion)
            {
                return (VersionedSaveLoadResult<TValue>)
                    Activator.CreateInstance(
                        typeof(VersionedSaveLoadResult<TValue>),
                        BindingFlags.Instance | BindingFlags.NonPublic,
                        null,
                        new object[]
                        {
                            status,
                            value,
                            schemaVersion,
                            schemaVersion,
                            string.Empty,
                        },
                        null);
            }
        }

        private sealed class LegacyMissionResultSaveService : ISaveService
        {
            private readonly float _bestRemainingSeconds;

            public string LastKey { get; private set; }
            public long LastSavedSequence { get; private set; }

            public LegacyMissionResultSaveService(
                float bestRemainingSeconds)
            {
                _bestRemainingSeconds = bestRemainingSeconds;
            }

            public Task SaveAsync<TValue>(
                string key,
                TValue value,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                LastKey = key;
                LastSavedSequence = (long)value.GetType()
                    .GetField("LastSequence")
                    .GetValue(value);
                return Task.CompletedTask;
            }

            public Task<TValue> LoadAsync<TValue>(
                string key,
                CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException();
            }

            public Task<SaveLoadResult<TValue>> TryLoadAsync<TValue>(
                string key,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                TValue value = (TValue)Activator.CreateInstance(
                    typeof(TValue),
                    true);
                value.GetType()
                    .GetField("BestRemainingSeconds")
                    .SetValue(value, _bestRemainingSeconds);
                return Task.FromResult(
                    SaveLoadResult<TValue>.Succeeded(value));
            }

            public Task<bool> ExistsAsync(
                string key,
                CancellationToken cancellationToken = default)
            {
                return Task.FromResult(true);
            }

            public Task DeleteAsync(
                string key,
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }

            public Task DeleteAllAsync(
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }
        }
    }
}
