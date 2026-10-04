using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using Game.Gameplay;
using Game.Persistent;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.PlayerProgress;
using UnityArchitect.Systems.Authentication;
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

        internal sealed class Fixture
        {
            internal GamePlayerProgressIntegrationTests.Context Context;
            internal Authentication Authentication = new Authentication();
            internal Remote Remote;
            internal Routes Routes = new Routes();
            internal GamePlayerCloudProgressService Service;
            internal PlayerProgressProfile Profile;
            internal PlayerProgressSnapshot CloudSnapshot;
            internal long Sequence => Context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence;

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

            internal void RecreateService()
            {
                Service = new GamePlayerCloudProgressService(Authentication, Remote, Remote, Context.Owner,
                    new GamePlayerProgressLoadFlow(Context.Owner), Context.Save);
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
            internal int Writes;
            internal int ClosedReads;
            internal PlayerProgressPendingUpload LastUpload;
            internal Action BeforeCompletion;
            internal PlayerProgressCloudWriteStatus WriteStatus = PlayerProgressCloudWriteStatus.Succeeded;
            internal Remote(PlayerProgressProfile profile) => Profile = profile;
            public bool TryCapture(out IPlayerProgressCloudReadOperation operation)
            {
                operation = new Read(this);
                return true;
            }
            public bool TryCaptureWrite(out IPlayerProgressCloudWriteOperation operation)
            {
                operation = new Write(this);
                return true;
            }
            public Task StopAndDrainAsync() => Task.CompletedTask;
            public void Resume() { }
            public Task CloseAsync() => Task.CompletedTask;

            private sealed class Read : IPlayerProgressCloudReadOperation
            {
                private readonly Remote _owner;
                internal Read(Remote owner) => _owner = owner;
                public PlayerProgressProfile Profile => _owner.Profile;
                public bool IsCurrent => true;
                public async Task<PlayerProgressCloudReadResult> ReadAsync(CancellationToken cancellationToken)
                {
                    if (_owner.ReadGate != null)
                    {
                        await _owner.ReadGate.Task;
                    }
                    return _owner.Result;
                }
                public Task CloseAsync()
                {
                    _owner.ClosedReads++;
                    return Task.CompletedTask;
                }
            }

            private sealed class Write : IPlayerProgressCloudWriteOperation
            {
                private readonly Remote _owner;
                private UnityCloudSaveEnvelopeCodec.Envelope _envelope;
                internal Write(Remote owner) => _owner = owner;
                public PlayerProgressProfile Profile => _owner.Profile;
                public bool IsCurrent => true;
                public byte[] Encode(PlayerProgressSnapshot snapshot, string candidateId, string operationId,
                    PlayerProgressCloudReference expectedReference)
                {
                    _envelope = new UnityCloudSaveEnvelopeCodec(32768).Encode(Profile, snapshot, candidateId,
                        operationId, expectedReference == null ? Array.Empty<PlayerProgressCloudReference>() :
                            new[] { expectedReference }, Array.Empty<PlayerProgressCloudReference>()).Value;
                    return _envelope.CopyBytes();
                }
                public async Task<PlayerProgressCloudWriteResult> WriteAsync(PlayerProgressUploadSubmission submission,
                    CancellationToken cancellationToken)
                {
                    Assert.That(submission.TryAcquireSend(out PlayerProgressPendingUpload upload), Is.True);
                    _owner.LastUpload = upload;
                    _owner.Writes++;
                    if (_owner.WriteGate != null)
                    {
                        await _owner.WriteGate.Task;
                    }
                    if (_owner.WriteStatus != PlayerProgressCloudWriteStatus.Succeeded)
                    {
                        return new PlayerProgressCloudWriteResult(_owner.WriteStatus);
                    }
                    PlayerProgressCloudReference reference = new PlayerProgressCloudReference(Profile.StorageKey,
                        upload.CandidateId, upload.SnapshotId, upload.ContentHash, Guid.NewGuid().ToString("N"));
                    _owner.Result = new PlayerProgressCloudReadResult(Profile,
                        PlayerProgressCloudReadStatus.ObservedCandidates, new[] { new PlayerProgressCloudCandidate(
                            reference, upload.OperationId, _envelope.Snapshot,
                            _envelope.Parents, _envelope.Selections) });
                    _owner.BeforeCompletion?.Invoke();
                    return new PlayerProgressCloudWriteResult(PlayerProgressCloudWriteStatus.Succeeded, reference);
                }
                public Task CloseAsync() => Task.CompletedTask;
            }
        }

        internal sealed class Routes : IApplicationRouteRestart
        {
            private Func<CancellationToken, UniTask> _replace;
            internal int Restarts;
            internal bool FailAfterReplace;
            public bool IsRestartPending { get; private set; }
            public async UniTask RestartAsync(Func<CancellationToken, UniTask> prepare,
                Func<CancellationToken, UniTask> replaceSession, CancellationToken cancellationToken)
            {
                Restarts++;
                await prepare(cancellationToken);
                _replace = replaceSession;
                IsRestartPending = true;
                await replaceSession(CancellationToken.None);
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
