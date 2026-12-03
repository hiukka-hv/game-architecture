using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using Game.Debugging;
using Game.Gameplay;
using Game.Persistent;
using NUnit.Framework;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.PlayerProgress.Tests
{
    public sealed class GamePlayerProgressLoadFlowTests
    {
        private GamePlayerProgressIntegrationTests.Context _context;
        private GamePlayerProgressLoadFlow _flow;
        private RecordingRestart _routes;

        [SetUp]
        public async Task SetUp()
        {
            _context = await GamePlayerProgressIntegrationTests.Context.CreateAsync();
            _flow = new GamePlayerProgressLoadFlow(_context.Owner);
            _routes = new RecordingRestart();
        }

        [TearDown]
        public async Task TearDown()
        {
            await _context.DisposeAsync();
        }

        [Test]
        public async Task LoadSavedAsync_WhenRuntimeHasUnsavedEdits_ReopensSavedDataAndInvalidatesOldConsumers()
        {
            await _context.SeedAsync(7);
            PlayerProgressSession original = _context.Owner.Session;
            MissionResultRepository oldRepository = new MissionResultRepository(_context.Owner);
            IDebugDataEditor oldEditor = _context.Editors.Find(MissionProgressDefinitions.Results.Id);
            await ChangeRuntimeAsync(99);
            await _flow.LoadSavedAsync(_routes);
            Assert.That(_routes.ReplaceCount, Is.EqualTo(1));
            Assert.That(_context.Owner.Session, Is.Not.SameAs(original));
            Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence, Is.EqualTo(7));
            Assert.That(_context.Owner.CanEditData, Is.True);
            Assert.That(_flow.HasPendingReload, Is.False);
            Assert.Throws<ObjectDisposedException>(() => original.BeginEdit());
            await ExpectFailure<InvalidOperationException>(
                oldRepository.RecordAsync(GamePlayerProgressIntegrationTests.CompletedMission()));
            await ExpectFailure<InvalidOperationException>(oldEditor.ReadAsync(default));
            MissionResultRepository fresh = new MissionResultRepository(_context.Owner);
            Assert.That((await fresh.RecordAsync(GamePlayerProgressIntegrationTests.CompletedMission())).Sequence,
                Is.EqualTo(8));
            Assert.That(await _context.Legacy.ExistsAsync(original.Profile.StorageKey + "-reload-backup"), Is.True);
            await _context.ReopenAsync();
            Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence, Is.EqualTo(8));
        }

        [Test]
        public async Task LoadSavedAsync_WhenBackupWriteFails_KeepsOriginalSessionAndEditors()
        {
            PlayerProgressSession original = _context.Owner.Session;
            _context.Save.FailWrites = true;
            await ExpectFailure<IOException>(_flow.LoadSavedAsync(_routes));
            Assert.That(_context.Owner.Session, Is.SameAs(original));
            Assert.That(_context.Owner.CanEditData, Is.True);
            Assert.That(_context.Editors.Find(MissionProgressDefinitions.Results.Id), Is.Not.Null);
            Assert.That(_flow.HasPendingReload, Is.False);
            Assert.That(_routes.ReplaceCount, Is.Zero);
        }

        [Test]
        public async Task LoadSavedAsync_WhenCallerCancelsBeforeTeardown_ResumesOriginalSession()
        {
            PlayerProgressSession original = _context.Owner.Session;
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                _routes.AfterPrepare = source.Cancel;
                await ExpectFailure<OperationCanceledException>(_flow.LoadSavedAsync(_routes, source.Token));
            }
            Assert.That(_context.Owner.Session, Is.SameAs(original));
            Assert.That(_context.Owner.CanEditData, Is.True);
            Assert.That(_flow.HasPendingReload, Is.False);
        }

        [Test]
        public async Task LoadSavedAsync_WhenAnOwnedOperationIsPending_DrainsBeforeCapturingSavedData()
        {
            PlayerProgressSession original = _context.Owner.Session;
            int notifications = 0;
            _context.Owner.Changed += () => notifications++;
            GamePlayerProgressService.Operation operation = _context.Owner.AcquireOperation(original);
            Task loading = _flow.LoadSavedAsync(_routes);
            try
            {
                Assert.That(loading.IsCompleted, Is.False);
                Assert.That(_context.Owner.CanEditData, Is.False);
                Assert.Throws<InvalidOperationException>(() => _context.Owner.AcquireOperation(original));
                PlayerProgressDraft draft = original.BeginEdit();
                draft.Set(MissionProgressDefinitions.Results, new MissionResultData { LastSequence = 4 });
                await operation.CommitAsync(draft, true, default);
                Assert.That(notifications, Is.Zero, "Old UI must not reenter progress during the handoff.");
            }
            finally
            {
                operation.Dispose();
            }
            await loading;
            Assert.That(notifications, Is.EqualTo(1));
            Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence, Is.EqualTo(4));
        }

        [Test]
        public async Task LoadSavedAsync_WhenReplacementWriteFails_RetryFinishesWithoutAcceptingOtherLoads()
        {
            await _context.SeedAsync(7);
            await ChangeRuntimeAsync(99);
            _routes.BeforeReplace = () => _context.Save.FailWrites = true;
            await ExpectFailure<IOException>(_flow.LoadSavedAsync(_routes));
            Assert.That(_flow.HasPendingReload, Is.True);
            Assert.That(_context.Owner.IsOpen, Is.False);
            await ExpectFailure<InvalidOperationException>(_flow.LoadSavedAsync(_routes));
            _context.Save.FailWrites = false;
            _routes.BeforeReplace = null;
            await _flow.RetryAsync();
            Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence, Is.EqualTo(7));
            Assert.That(_flow.HasPendingReload, Is.False);
        }

        [Test]
        public async Task LoadSavedAsync_WhenRouteEntryFails_RetryDoesNotReplaceTheNewSessionAgain()
        {
            await _context.SeedAsync(7);
            _routes.FailEntry = true;
            int recoveryRequests = 0;
            _flow.RecoveryRequired += () => recoveryRequests++;
            await ExpectFailure<InvalidOperationException>(_flow.LoadSavedAsync(_routes));
            Assert.That(recoveryRequests, Is.EqualTo(1));
            PlayerProgressSession reopened = _context.Owner.Session;
            Assert.That(_context.Owner.CanEditData, Is.False);
            Assert.That(_flow.HasPendingReload, Is.True);
            int writes = _context.Save.WriteCount;
            _routes.FailEntry = false;
            await _flow.RetryAsync();
            Assert.That(_context.Owner.Session, Is.SameAs(reopened));
            Assert.That(recoveryRequests, Is.EqualTo(1));
            Assert.That(_routes.ReplaceCount, Is.EqualTo(1));
            Assert.That(_context.Save.WriteCount, Is.EqualTo(writes));
            Assert.That(_context.Owner.CanEditData, Is.True);
        }

        [Test]
        public async Task ShutdownAsync_WhenReloadRequiresRecovery_ClosesWithoutWaitingForUserRetry()
        {
            _routes.FailEntry = true;
            await ExpectFailure<InvalidOperationException>(_flow.LoadSavedAsync(_routes));
            await _context.Owner.ShutdownAsync();
            Assert.That(_context.Owner.IsOpen, Is.False);
        }

        [Test]
        public async Task Load_WhenRollbackRegistrationFails_RetainsBothFailuresAndAllowsCleanupRetry()
        {
            PlayerProgressSession original = _context.Owner.Session;
            IDebugDataEditor foreign = new ForeignEditor(MissionProgressDefinitions.Results.Id);
            InvalidOperationException routeFailure = new InvalidOperationException("route prepare failed");
            _routes.AfterPrepare = () =>
            {
                _context.Editors.Register(foreign);
                throw routeFailure;
            };

            try
            {
                AggregateException failure = await Game.Tests.AsyncAssert.ThrowsAsync<AggregateException>(() => _flow.LoadSavedAsync(_routes));
                Assert.That(failure.InnerExceptions, Does.Contain(routeFailure));
                Assert.That(failure.InnerExceptions, Has.Count.EqualTo(2));
                Assert.That(_flow.HasPendingReload, Is.True);
            }
            finally
            {
                await _context.Editors.UnregisterAsync(foreign);
            }

            await _flow.RetryAsync();
            Assert.That(_flow.HasPendingReload, Is.False);
            Assert.That(_context.Owner.Session, Is.SameAs(original));
            Assert.That(_context.Owner.CanEditData, Is.True);
        }

        private sealed class ForeignEditor : IDebugDataEditor
        {
            public ForeignEditor(string key) => Key = key;
            public string Key { get; }
            public DebugDataCapabilities Capabilities => DebugDataCapabilities.ReadOnly;
            public Task<DebugDataSnapshot> ReadAsync(CancellationToken token) => throw new NotSupportedException();
            public Task<DebugDataApplyResult> WriteAsync(DebugDataSnapshot baseline, DebugDataSnapshot draft, bool persist, CancellationToken token)
                => throw new NotSupportedException();
        }

        private async Task ChangeRuntimeAsync(long sequence)
        {
            PlayerProgressSession session = _context.Owner.Session;
            PlayerProgressDraft draft = session.BeginEdit();
            draft.Set(MissionProgressDefinitions.Results, new MissionResultData { LastSequence = sequence });
            Assert.That((await _context.Owner.CommitAsync(session, draft, false)).Success, Is.True);
        }

        private static async Task ExpectFailure<TException>(Task operation) where TException : Exception
        {
            try
            {
                await operation;
            }
            catch (TException)
            {
                return;
            }
            Assert.Fail("Expected " + typeof(TException).Name);
        }

        private sealed class RecordingRestart : IApplicationRouteRestart
        {
            private Func<CancellationToken, UniTask> _replace;
            internal Action AfterPrepare;
            internal Action BeforeReplace;
            internal bool FailEntry;
            internal int ReplaceCount;
            public bool IsRestartPending { get; private set; }

            public async UniTask RestartAsync(Func<CancellationToken, UniTask> prepare,
                Func<CancellationToken, UniTask> replaceSession, CancellationToken cancellationToken = default)
            {
                await prepare(cancellationToken);
                AfterPrepare?.Invoke();
                cancellationToken.ThrowIfCancellationRequested();
                IsRestartPending = true;
                _replace = replaceSession;
                await RetryRestartAsync();
            }

            public async UniTask RetryRestartAsync(CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (_replace != null)
                {
                    BeforeReplace?.Invoke();
                    await _replace(CancellationToken.None);
                    ReplaceCount++;
                    _replace = null;
                }
                if (FailEntry)
                {
                    throw new InvalidOperationException("Expected route entry failure.");
                }
                IsRestartPending = false;
            }
        }
    }
}
