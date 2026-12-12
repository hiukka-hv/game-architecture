using Game.Tests.Samples;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;
using UnityArchitect.Systems.Threading;
using UnityEngine;
using Kind = Game.Persistent.GamePlayerCloudFailureKind;
using Operation = Game.Persistent.GamePlayerCloudOperation;
using Stage = Game.Persistent.GamePlayerCloudStage;
using State = Game.Persistent.GamePlayerCloudProgressSnapshot.State;

namespace Game.PlayerProgress.Tests
{
    public sealed class GamePlayerCloudDiagnosticsTests
    {
        private const string SensitiveText = "token=secret; https://host/private; player=A; payload=private-save";
        private GamePlayerCloudProgressTests.Fixture _fixture;
        private RecordingLog _logging;

        [SetUp]
        public async Task SetUp()
        {
            _fixture = await GamePlayerCloudProgressTests.Fixture.CreateAsync();
            _logging = new RecordingLog();
            _fixture.RecreateService(_logging);
        }

        [TearDown]
        public async Task TearDown()
        {
            _fixture.Remote.ReadGate?.TrySetResult(true);
            _fixture.Remote.WriteGate?.TrySetResult(true);
            _fixture.Context.Save.FailKeySuffix = null;
            await _fixture.DisposeAsync();
        }

        [Test]
        public async Task Save_WhenBeginAndCleanupFail_PreservesBothDiagnosticStages()
        {
            GamePlayerCloudProgressTests.PreparationFailure setup =
                await GamePlayerCloudProgressTests.PreparationFailure.CreateAsync(false, _logging);
            try
            {
                setup.Save.Armed = true;
                setup.Save.FailCleanup = true;
                await setup.Fixture.Service.SaveAsync();
                Assert.That(setup.Fixture.Service.LastDiagnostic.Stage, Is.EqualTo(Stage.BeginSubmission));
                Assert.That(setup.Fixture.Service.LastDiagnostic.Kind, Is.EqualTo(Kind.LocalPersistence));
                Assert.That(_logging.Messages.Exists(message => message.Contains("CancelPreparedUpload")), Is.True);
                Assert.That(setup.Fixture.Remote.Writes, Is.Zero);
                setup.Save.Armed = false;
                await setup.Fixture.Service.RetryRecoveryAsync();
                Assert.That(setup.Fixture.Service.LastDiagnostic, Is.Null);
                Assert.That(setup.Fixture.Remote.Writes, Is.Zero);
            }
            finally
            {
                await setup.CloseAsync();
            }
        }

        [Test]
        public async Task Check_WhenConditionalReconciliationCannotPersist_ReportsLocalStageAndClearsAfterRetry()
        {
            await _fixture.LoadAsync();
            await _fixture.Context.SeedAsync(10);
            _fixture.Remote.LoseCompletion = true;
            await _fixture.Service.SaveAsync();
            _fixture.Remote.CanRecoverConditionalUpdates = true;
            _fixture.Context.Save.FailWrites = true;
            await _fixture.Service.CheckAsync();
            AssertDiagnostic(Operation.Check, Stage.ReconcileConditionalUpload, Kind.LocalPersistence);
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Recovery));
            _fixture.Context.Save.FailWrites = false;
            await _fixture.Service.RetryRecoveryAsync();
            Assert.That(_fixture.Service.LastDiagnostic, Is.Null);
            Assert.That(_fixture.Service.Capture().CanSave, Is.True);
            Assert.That(_fixture.Remote.Writes, Is.EqualTo(1));
        }

        [Test]
        public async Task Save_WhenPreSendCleanupFails_PreservesPrimaryAndReportsLocalRecoveryFailure()
        {
            await _fixture.LoadAsync();
            await _fixture.Context.SeedAsync(10);
            _fixture.Remote.BeforeSend = () =>
            {
                _fixture.Context.Save.FailWrites = true;
                throw new IOException(SensitiveText);
            };
            await _fixture.Service.SaveAsync();
            AssertDiagnostic(Operation.Save, Stage.WriteCloud, Kind.Provider);
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Recovery));
            Assert.That(_logging.Messages.Exists(message =>
                message.Contains("stage=CancelUnsubmittedUpload") && message.Contains("kind=LocalPersistence")), Is.True);
            Assert.That(_logging.Messages.Exists(message => message.Contains(SensitiveText)), Is.False);
            await _fixture.Service.RetryRecoveryAsync();
            AssertDiagnostic(Operation.RetryRecovery, Stage.CancelUnsubmittedUpload, Kind.LocalPersistence);
            Assert.That(_fixture.Remote.Writes, Is.Zero);
            _fixture.Context.Save.FailWrites = false;
            await _fixture.Service.RetryRecoveryAsync();
            Assert.That(_fixture.Service.LastDiagnostic, Is.Null);
            Assert.That(_fixture.Service.Capture().CanSave, Is.True);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Save_WhenPreSendFailureIsCleanedUp_PreservesProviderOrCancellationCause(bool canceled)
        {
            await _fixture.LoadAsync();
            await _fixture.Context.SeedAsync(10);
            _fixture.Remote.BeforeSend = () =>
            {
                if (canceled)
                {
                    throw new OperationCanceledException(SensitiveText);
                }
                throw new IOException(SensitiveText);
            };
            await _fixture.Service.SaveAsync();
            AssertDiagnostic(Operation.Save, Stage.WriteCloud, canceled ? Kind.Canceled : Kind.Provider);
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.PendingUpload, Is.Null);
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Unavailable));
            Assert.That(_fixture.Remote.Writes, Is.Zero);
        }

        [TestCase(PlayerProgressCloudReadStatus.Incomplete, "Provider")]
        [TestCase(PlayerProgressCloudReadStatus.InvalidData, "InvalidData")]
        [TestCase(PlayerProgressCloudReadStatus.UnsupportedVersion, "InvalidData")]
        [TestCase(PlayerProgressCloudReadStatus.IdentityMismatch, "Authentication")]
        [TestCase(PlayerProgressCloudReadStatus.StaleSession, "Authentication")]
        [TestCase(PlayerProgressCloudReadStatus.LimitExceeded, "Capacity")]
        [TestCase(PlayerProgressCloudReadStatus.Canceled, "Canceled")]
        [TestCase(PlayerProgressCloudReadStatus.Timeout, "Timeout")]
        public async Task Check_WhenProviderReturnsFailure_RetainsStatusAndBlocksWrites(
            PlayerProgressCloudReadStatus status, string kind)
        {
            byte[] before = _fixture.Context.ReadProfileFile();
            _fixture.Remote.Result = new PlayerProgressCloudReadResult(_fixture.Profile, status,
                Array.Empty<PlayerProgressCloudCandidate>());
            await _fixture.Service.CheckAsync();
            GamePlayerCloudDiagnostic diagnostic = _fixture.Service.LastDiagnostic;
            Assert.That(diagnostic.Operation, Is.EqualTo(Operation.Check));
            Assert.That(diagnostic.Stage, Is.EqualTo(Stage.ReadCloud));
            Assert.That(diagnostic.Kind.ToString(), Is.EqualTo(kind));
            Assert.That(diagnostic.ReadStatus, Is.EqualTo(status));
            Assert.That(_logging.Messages.Count, Is.EqualTo(1));
            Assert.That(_logging.Levels[0], Is.EqualTo(status == PlayerProgressCloudReadStatus.Canceled
                ? LogLevel.Information : LogLevel.Warning));
            Assert.That(_fixture.Service.Capture().CanSave, Is.False);
            Assert.That(_fixture.Service.IsBusy, Is.False);
            Assert.That(_fixture.Remote.ClosedReads, Is.EqualTo(1));
            Assert.That(_fixture.Remote.Writes, Is.Zero);
            CollectionAssert.AreEqual(before, _fixture.Context.ReadProfileFile());
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task RequestLoad_WhenReaderThrows_DistinguishesCancellationAndSanitizesCause(bool canceled)
        {
            await _fixture.Service.CheckAsync();
            _fixture.Remote.ReadFailure = canceled ? new OperationCanceledException(SensitiveText)
                : new IOException(SensitiveText);
            await _fixture.Service.RequestLoadAsync();
            AssertDiagnostic(Operation.RequestLoad, Stage.ReadCloud, canceled ? Kind.Canceled : Kind.Provider);
            Assert.That(_fixture.Service.LastDiagnostic.ExceptionType,
                Is.EqualTo(canceled ? nameof(OperationCanceledException) : nameof(IOException)));
            AssertSafeDiagnostic();
            Assert.That(_fixture.Service.Capture().CanSave, Is.False);
        }

        [Test]
        public async Task Check_WhenReadAndCleanupFail_PreservesPrimaryAndReportsCleanupSeparately()
        {
            _fixture.Remote.ReadFailure = new TimeoutException(SensitiveText);
            _fixture.Remote.CloseReadFailure = new IOException(SensitiveText);
            await _fixture.Service.CheckAsync();
            AssertDiagnostic(Operation.Check, Stage.ReadCloud, Kind.Timeout);
            Assert.That(_logging.Messages.Count, Is.EqualTo(2));
            Assert.That(_logging.Messages[1], Does.Contain("stage=CloseRead"));
            Assert.That(_fixture.Remote.ClosedReads, Is.EqualTo(1));
            AssertSafeDiagnostic();
        }

        [Test]
        public async Task Check_WhenOnlyCleanupFails_IdentifiesCleanupWithoutUnlockingSave()
        {
            _fixture.Remote.CloseReadFailure = new IOException(SensitiveText);
            await _fixture.Service.CheckAsync();
            AssertDiagnostic(Operation.Check, Stage.CloseRead, Kind.Provider);
            Assert.That(_fixture.Service.Capture().CanSave, Is.False);
            Assert.That(_fixture.Sequence, Is.EqualTo(2));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Check_WhenIdentityExpires_ReportsAuthenticationAndPreservesLocal(bool replaceIdentity)
        {
            if (replaceIdentity)
            {
                _fixture.Remote.BeforeReadCompletion = () => _fixture.Authentication.CurrentSession = null;
            }
            else
            {
                _fixture.Remote.IsReadCurrent = false;
            }
            await _fixture.Service.CheckAsync();
            AssertDiagnostic(Operation.Check, Stage.ValidateIdentity, Kind.Authentication);
            Assert.That(_fixture.Service.Capture().CanSave, Is.False);
            Assert.That(_fixture.Sequence, Is.EqualTo(2));
            Assert.That(_fixture.Remote.ClosedReads, Is.EqualTo(1));
        }

        [Test]
        public async Task Check_WhenReaderCannotBeCaptured_ReportsProviderBoundary()
        {
            _fixture.Remote.CanCaptureRead = false;
            await _fixture.Service.CheckAsync();
            AssertDiagnostic(Operation.Check, Stage.CaptureRead, Kind.Provider);
            Assert.That(_fixture.Remote.ClosedReads, Is.Zero);
        }

        [Test]
        public async Task Save_WhenWriterCannotBeCaptured_ReportsProviderWithoutStagingUpload()
        {
            await PrepareSaveAsync();
            _fixture.Remote.CanCaptureWrite = false;
            await _fixture.Service.SaveAsync();
            AssertDiagnostic(Operation.Save, Stage.CaptureWrite, Kind.Provider);
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.PendingUpload, Is.Null);
            Assert.That(_fixture.Remote.Writes, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Save_WhenWriterSessionExpires_KeepsOwnershipRules(bool afterSend)
        {
            await PrepareSaveAsync();
            if (afterSend)
            {
                _fixture.Remote.BeforeCompletion = () => _fixture.Remote.IsWriteCurrent = false;
            }
            else
            {
                _fixture.Remote.IsWriteCurrent = false;
            }
            await _fixture.Service.SaveAsync();
            AssertDiagnostic(Operation.Save, afterSend ? Stage.WriteCloud : Stage.ValidateIdentity,
                Kind.Authentication);
            Assert.That(_fixture.Remote.Writes, Is.EqualTo(afterSend ? 1 : 0));
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.PendingUpload != null, Is.EqualTo(afterSend));
            Assert.That(_fixture.Service.Capture().CanSave, Is.False);
        }

        [Test]
        public async Task SaveLocal_WhenDiskWriteFails_RetainsDirtyDataAndAllowsSuccessfulRetry()
        {
            PlayerProgressSession session = _fixture.Context.Owner.Session;
            PlayerProgressDraft draft = session.BeginEdit();
            draft.Set(SampleProgressDefinitions.Results, new SampleResultData { LastSequence = 17 });
            await _fixture.Context.Owner.CommitAsync(session, draft, false);
            byte[] before = _fixture.Context.ReadProfileFile();
            _fixture.Context.Save.FailWrites = true;
            await _fixture.Service.SaveLocalAsync();
            AssertDiagnostic(Operation.SaveLocal, Stage.SaveLocal, Kind.LocalPersistence);
            Assert.That(_fixture.Service.LastDiagnostic.ExceptionType, Is.EqualTo(nameof(IOException)));
            Assert.That(session.IsDirty, Is.True);
            Assert.That(_fixture.Sequence, Is.EqualTo(17));
            CollectionAssert.AreEqual(before, _fixture.Context.ReadProfileFile());
            _fixture.Context.Save.FailWrites = false;
            await _fixture.Service.SaveLocalAsync();
            Assert.That(_fixture.Service.LastDiagnostic, Is.Null);
            Assert.That(session.IsDirty, Is.False);
            Assert.That(_fixture.Remote.Writes, Is.Zero);
        }

        [Test]
        public async Task SaveLocal_WhenSessionReturnsClosed_RetainsCommitStatus()
        {
            await _fixture.Context.Owner.Session.CloseAsync();
            await _fixture.Service.SaveLocalAsync();
            AssertDiagnostic(Operation.SaveLocal, Stage.SaveLocal, Kind.LocalPersistence);
            Assert.That(_fixture.Service.LastDiagnostic.CommitStatus, Is.EqualTo(PlayerProgressCommitStatus.Closed));
        }

        [Test]
        public async Task SaveLocal_WhenCanceledBeforeStart_ReportsCancellationWithoutWriting()
        {
            int writes = _fixture.Context.Save.WriteCount;
            await _fixture.Service.SaveLocalAsync(new CancellationToken(true));
            AssertDiagnostic(Operation.SaveLocal, Stage.SaveLocal, Kind.Canceled);
            Assert.That(_fixture.Context.Save.WriteCount, Is.EqualTo(writes));
            Assert.That(_logging.Levels, Is.EqualTo(new[] { LogLevel.Information }));
        }

        [Test]
        public async Task Defer_WhenDecisionWriteFails_IdentifiesLocalDecisionBoundary()
        {
            await _fixture.Service.CheckAsync();
            _fixture.Context.Save.FailWrites = true;
            await _fixture.Service.DeferAsync();
            AssertDiagnostic(Operation.Defer, Stage.WriteDecision, Kind.LocalPersistence);
            Assert.That(_fixture.Remote.Writes, Is.Zero);
            Assert.That(_fixture.Sequence, Is.EqualTo(2));
        }

        [TestCase(PlayerProgressCloudWriteStatus.Unknown)]
        [TestCase(PlayerProgressCloudWriteStatus.Rejected)]
        [TestCase(PlayerProgressCloudWriteStatus.Conflict)]
        public async Task Save_WhenWriterReturnsFailure_RetainsStatusAndPendingJournal(
            PlayerProgressCloudWriteStatus status)
        {
            await PrepareSaveAsync();
            _fixture.Remote.WriteStatus = status;
            await _fixture.Service.SaveAsync();
            AssertDiagnostic(Operation.Save, Stage.WriteCloud,
                status == PlayerProgressCloudWriteStatus.Conflict ? Kind.Conflict : Kind.Provider);
            Assert.That(_fixture.Service.LastDiagnostic.WriteStatus, Is.EqualTo(status));
            AssertPendingUpload();
            await _fixture.Service.SaveAsync();
            Assert.That(_fixture.Remote.Writes, Is.EqualTo(1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Save_WhenWriteThrowsAfterSend_KeepsUnknownEvenWhenCleanupFails(bool cleanupFails)
        {
            await PrepareSaveAsync();
            _fixture.Remote.WriteFailure = new OperationCanceledException(SensitiveText);
            if (cleanupFails)
            {
                _fixture.Remote.CloseWriteFailure = new IOException(SensitiveText);
            }
            await _fixture.Service.SaveAsync();
            AssertDiagnostic(Operation.Save, Stage.WriteCloud, Kind.Canceled);
            AssertPendingUpload();
            Assert.That(_fixture.Remote.ClosedWrites, Is.EqualTo(1));
            Assert.That(_logging.Messages.Count, Is.EqualTo(cleanupFails ? 2 : 1));
            AssertSafeDiagnostic();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ConfirmLoad_WhenRouteFailsAfterReplace_KeepsRecoveryAndCanRetry(bool canceled)
        {
            await _fixture.Service.CheckAsync();
            _fixture.Routes.FailureAfterReplace = canceled ? new OperationCanceledException(SensitiveText)
                : new InvalidOperationException(SensitiveText);
            await _fixture.Service.ConfirmLoadAsync(_fixture.Routes);
            AssertDiagnostic(Operation.ConfirmLoad, Stage.Reload, canceled ? Kind.Canceled : Kind.Recovery);
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Recovery));
            Assert.That(_fixture.Service.BlocksAccountChange, Is.True);
            Assert.That(_fixture.Service.Capture().CanSave, Is.False);
            Assert.That(_fixture.Sequence, Is.EqualTo(9));
            await _fixture.Service.RetryRecoveryAsync();
            Assert.That(_fixture.Service.LastDiagnostic, Is.Null);
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Ready));
            Assert.That(_fixture.Service.BlocksAccountChange, Is.False);
        }

        [Test]
        public async Task Save_WhenAcknowledgementFails_ReportsLocalFailureAndRetainsRecovery()
        {
            await PrepareSaveAsync();
            _fixture.Remote.BeforeCompletion = () => _fixture.Context.Save.FailWrites = true;
            await _fixture.Service.SaveAsync();
            AssertDiagnostic(Operation.Save, Stage.AcknowledgeUpload, Kind.LocalPersistence);
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Recovery));
            Assert.That(_fixture.Service.BlocksAccountChange, Is.True);
            await _fixture.Service.RetryRecoveryAsync();
            AssertDiagnostic(Operation.RetryRecovery, Stage.AcknowledgeUpload, Kind.LocalPersistence);
            _fixture.Context.Save.FailWrites = false;
            await _fixture.Service.RetryRecoveryAsync();
            Assert.That(_fixture.Service.LastDiagnostic, Is.Null);
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Ready));
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.PendingUpload, Is.Null);
            Assert.That(_fixture.Remote.Writes, Is.EqualTo(1));
        }

        [Test]
        public async Task Save_WhenStagingWriteFails_ReportsLocalFailureBeforeNetwork()
        {
            await PrepareSaveAsync();
            _fixture.Remote.BeforeReadCompletion = () => _fixture.Context.Save.FailWrites = true;
            await _fixture.Service.SaveAsync();
            AssertDiagnostic(Operation.Save, Stage.PrepareUpload, Kind.LocalPersistence);
            Assert.That(_fixture.Remote.Writes, Is.Zero);
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.PendingUpload, Is.Null);
        }

        [Test]
        public async Task InitialSave_WhenCapacityRejected_RetainsCapacityKindAndNeverSends()
        {
            _fixture.Remote.Result = _fixture.Empty();
            await _fixture.Service.CheckAsync();
            _fixture.Remote.RejectCapacity = true;
            await _fixture.Service.ConfirmInitialSaveAsync(_fixture.Routes);
            AssertDiagnostic(Operation.InitialSave, Stage.Encode, Kind.Capacity);
            Assert.That(_fixture.Service.LastDiagnostic.CapacityKind,
                Is.EqualTo(PlayerProgressCapacityKind.CloudEnvelope));
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.UploadLimit));
            Assert.That(_fixture.Remote.Writes, Is.Zero);
        }

        [Test]
        public async Task Check_WhenImportHasMissingSections_ReportsPreparationStatusWithoutPayload()
        {
            _fixture.CloudSnapshot = new PlayerProgressSnapshot(Guid.NewGuid().ToString("N"),
                new[] { _fixture.CloudSnapshot.Sections[0] });
            _fixture.Remote.Result = _fixture.CandidateResult();
            await _fixture.Service.CheckAsync();
            AssertDiagnostic(Operation.Check, Stage.ValidateImport, Kind.InvalidData);
            Assert.That(_fixture.Service.LastDiagnostic.PreparationStatus,
                Is.EqualTo(PlayerProgressPreparationStatus.MissingSection));
            Assert.That(_fixture.Service.Capture().CanSave, Is.False);
            Assert.That(_fixture.Sequence, Is.EqualTo(2));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public async Task Check_WhenLoggingIsDisabledOrFails_RetainsDiagnosisAndSafeState(int mode)
        {
            _logging.Disabled = mode == 0;
            _logging.FailEnabledCheck = mode == 1;
            _logging.FailWrite = mode == 2;
            _fixture.Remote.ReadFailure = new Exception(SensitiveText, new IOException(SensitiveText));
            await _fixture.Service.CheckAsync();
            AssertDiagnostic(Operation.Check, Stage.ReadCloud, Kind.Provider);
            Assert.That(_fixture.Service.LastDiagnostic.ExceptionType, Is.EqualTo("Unexpected"));
            Assert.That(_fixture.Service.Capture().CanSave, Is.False);
            Assert.That(_logging.Messages, Is.Empty);
            AssertSafeDiagnostic();
        }

        [Test]
        public async Task Check_WhenCustomExceptionContainsSecrets_LogsOnlyAllowlistedClassification()
        {
            _fixture.Remote.ReadFailure = new Exception(SensitiveText, new IOException(SensitiveText));
            await _fixture.Service.CheckAsync();
            Assert.That(_logging.Messages.Count, Is.EqualTo(1));
            AssertSafeDiagnostic();
        }

        [Test]
        public async Task Check_WhenRetrySucceedsOrAccountResets_ClearsOldDiagnostic()
        {
            _fixture.Remote.ReadFailure = new IOException(SensitiveText);
            await _fixture.Service.CheckAsync();
            Assert.That(_fixture.Service.LastDiagnostic, Is.Not.Null);
            _fixture.Remote.ReadFailure = null;
            await _fixture.Service.CheckAsync();
            Assert.That(_fixture.Service.LastDiagnostic, Is.Null);
            _fixture.Remote.ReadFailure = new IOException(SensitiveText);
            await _fixture.Service.CheckAsync();
            _fixture.Service.Reset();
            Assert.That(_fixture.Service.LastDiagnostic, Is.Null);
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Guest));
        }

        [Test]
        public async Task Save_WhenBusyOrUnsafeRequestIsIgnored_PreservesTheActiveOperation()
        {
            await PrepareSaveAsync();
            _fixture.Remote.WriteGate = new TaskCompletionSource<bool>();
            _fixture.Remote.WriteStatus = PlayerProgressCloudWriteStatus.Unknown;
            Task saving = _fixture.Service.SaveAsync();
            try
            {
                await _fixture.Service.CheckAsync();
                Assert.That(_fixture.Service.IsBusy, Is.True);
            }
            finally
            {
                _fixture.Remote.WriteGate.TrySetResult(true);
                await saving;
            }
            GamePlayerCloudDiagnostic diagnostic = _fixture.Service.LastDiagnostic;
            await _fixture.Service.SaveAsync();
            Assert.That(_fixture.Service.LastDiagnostic, Is.SameAs(diagnostic));
            Assert.That(diagnostic.Operation, Is.EqualTo(Operation.Save));
            Assert.That(_fixture.Remote.Writes, Is.EqualTo(1));
        }

        [Test]
        public async Task Installer_WhenResolvedWithProjectLogging_ReportsThroughRegisteredSink()
        {
            GameObject host = new GameObject(nameof(GamePlayerCloudDiagnosticsTests));
            try
            {
                PlayerAccountInstaller installer = host.AddComponent<PlayerAccountInstaller>();
                ApplicationBuilder builder = new ApplicationBuilder();
                builder.Services.AddSingleton<ILogService>(_logging);
                builder.Services.AddSingleton<IMainThreadDispatcher>(new Dispatcher());
                builder.Services.AddSingleton<GamePlayerProgressService>(_fixture.Context.Owner);
                builder.Services.AddSingleton<GamePlayerProgressLoadFlow>(
                    new GamePlayerProgressLoadFlow(_fixture.Context.Owner));
                builder.Services.AddSingleton<IVersionedSaveService>(_fixture.Context.Save);
                ((IModule)installer).ConfigureServices(builder.Services);
                using (IApplication application = builder.Build())
                {
                    GamePlayerCloudProgressService service = application.Services
                        .GetRequiredService<GamePlayerCloudProgressService>();
                    try
                    {
                        await service.SaveLocalAsync(new CancellationToken(true));
                        Assert.That(service.LastDiagnostic.Kind, Is.EqualTo(Kind.Canceled));
                        Assert.That(_logging.Messages.Count, Is.EqualTo(1));
                    }
                    finally
                    {
                        await service.CloseAsync();
                        await application.Services.GetRequiredService<PlayerCloudRuntime>().CloseAsync();
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public async Task Check_WhenDecisionReadThrows_ReportsLocalBoundaryAndPreservesConsent()
        {
            await _fixture.Service.CloseAsync();
            _fixture.Service = new GamePlayerCloudProgressService(_fixture.Authentication,
                _fixture.Remote, _fixture.Remote, _fixture.Context.Owner,
                new GamePlayerProgressLoadFlow(_fixture.Context.Owner),
                new UnreadableDecisionSave(_fixture.Context.Save), _logging);
            await _fixture.Service.CheckAsync();
            AssertDiagnostic(Operation.Check, Stage.ReadDecision, Kind.LocalPersistence);
            Assert.That(_fixture.Service.Capture().CanSave, Is.False);
            Assert.That(_fixture.Sequence, Is.EqualTo(2));
            Assert.That(_fixture.Remote.Writes, Is.Zero);
            AssertSafeDiagnostic();
        }

        [Test]
        public async Task Close_WhenReadIsPending_DrainsWithoutBlamingAuthentication()
        {
            _fixture.Remote.ReadGate = new TaskCompletionSource<bool>();
            Task checking = _fixture.Service.CheckAsync();
            Task closing = _fixture.Service.CloseAsync();
            Assert.That(closing.IsCompleted, Is.False);
            _fixture.Remote.ReadGate.TrySetResult(true);
            await checking;
            await closing;
            // Closing drains the read; the shutdown itself is not reported as a failure.
            Assert.That(_fixture.Service.LastDiagnostic, Is.Null);
            Assert.That(_fixture.Service.IsBusy, Is.False);
            Assert.That(_fixture.Remote.ClosedReads, Is.EqualTo(1));
            GamePlayerCloudDiagnostic diagnostic = _fixture.Service.LastDiagnostic;
            await _fixture.Service.CheckAsync();
            Assert.That(_fixture.Service.LastDiagnostic, Is.SameAs(diagnostic));
            Assert.That(_fixture.Service.Capture().CanSave, Is.False);
        }

        private async Task PrepareSaveAsync()
        {
            await _fixture.LoadAsync();
            await _fixture.Context.SeedAsync(12);
        }

        private void AssertDiagnostic(Operation operation, Stage stage, Kind kind)
        {
            GamePlayerCloudDiagnostic diagnostic = _fixture.Service.LastDiagnostic;
            Assert.That(diagnostic, Is.Not.Null);
            Assert.That(diagnostic.Operation, Is.EqualTo(operation));
            Assert.That(diagnostic.Stage, Is.EqualTo(stage));
            Assert.That(diagnostic.Kind, Is.EqualTo(kind));
            Assert.That(_fixture.Service.IsBusy, Is.False);
        }

        private void AssertPendingUpload()
        {
            Assert.That(_fixture.Service.Capture().Status, Is.EqualTo(State.Unknown));
            Assert.That(_fixture.Service.Capture().CanSave, Is.False);
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.PendingUpload, Is.Not.Null);
        }

        private void AssertSafeDiagnostic()
        {
            Assert.That(_fixture.Service.LastDiagnostic.ToString(), Does.Not.Contain(SensitiveText));
            foreach (string message in _logging.Messages)
            {
                Assert.That(message, Does.Not.Contain(SensitiveText));
                Assert.That(message.Length, Is.LessThan(1024));
            }
            Assert.That(_logging.ExceptionCalls, Is.Zero);
        }

        private sealed class UnreadableDecisionSave : IVersionedSaveService
        {
            private readonly IVersionedSaveService _inner;

            internal UnreadableDecisionSave(IVersionedSaveService inner) => _inner = inner;

            public Task SaveAsync<TValue>(string key, TValue value, int schemaVersion,
                CancellationToken cancellationToken = default)
            {
                return _inner.SaveAsync(key, value, schemaVersion, cancellationToken);
            }

            public Task<VersionedSaveLoadResult<TValue>> TryLoadAsync<TValue>(string key, int targetSchemaVersion,
                CancellationToken cancellationToken = default)
            {
                throw new IOException(SensitiveText);
            }
        }

        private sealed class Dispatcher : IMainThreadDispatcher
        {
            public bool IsMainThread => true;

            public bool TryPost(Action action)
            {
                action();
                return true;
            }

            public void Post(Action action) => action();

            public Task InvokeAsync(Action action, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                action();
                return Task.CompletedTask;
            }

            public Task<TResult> InvokeAsync<TResult>(Func<TResult> function,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(function());
            }
        }

        private sealed class RecordingLog : ILogService
        {
            internal readonly List<string> Messages = new List<string>();
            internal readonly List<LogLevel> Levels = new List<LogLevel>();
            internal bool Disabled;
            internal bool FailEnabledCheck;
            internal bool FailWrite;
            internal int ExceptionCalls;

            public ILogService ForSource(string source) => this;

            public bool IsEnabled(LogLevel level)
            {
                if (FailEnabledCheck)
                {
                    throw new InvalidOperationException(SensitiveText);
                }
                return !Disabled;
            }

            public void Log(LogLevel level, string message)
            {
                if (FailWrite)
                {
                    throw new IOException(SensitiveText);
                }
                Messages.Add(message);
                Levels.Add(level);
            }

            public void Log(LogLevel level, string message, Exception exception)
            {
                ExceptionCalls++;
                Log(level, message);
            }
        }
    }
}
