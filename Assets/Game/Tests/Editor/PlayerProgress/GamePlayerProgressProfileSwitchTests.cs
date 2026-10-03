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
    public sealed class GamePlayerProgressProfileSwitchTests
    {
        private GamePlayerProgressIntegrationTests.Context _context;
        private GamePlayerProgressLoadFlow _flow;
        private RecordingRestart _routes;
        private PlayerProgressProfile _target;

        [SetUp]
        public async Task SetUp()
        {
            _context = await GamePlayerProgressIntegrationTests.Context.CreateAsync();
            _target = await _context.SeedOtherProfileAsync(20);
            _flow = new GamePlayerProgressLoadFlow(_context.Owner);
            _routes = new RecordingRestart();
        }

        [TearDown]
        public async Task TearDown()
        {
            await _context.DisposeAsync();
        }

        [Test]
        public async Task SwitchProfileAsync_WhenTargetExists_PreservesBothProfilesAndRejectsOldConsumers()
        {
            PlayerProgressSession original = _context.Owner.Session;
            MissionResultRepository repository = new MissionResultRepository(_context.Owner);
            IDebugDataEditor editor = _context.Editors.Find(MissionProgressDefinitions.Results.Id);
            PlayerProgressDraft stale = original.BeginEdit();
            await ChangeRuntimeAsync(9);
            await _flow.SwitchProfileAsync(_routes, _target);
            Assert.That(_context.Owner.Session.Profile.StorageKey, Is.EqualTo(_target.StorageKey));
            AssertSequence(20);
            Assert.That(_context.Owner.CanEditData, Is.True);
            Assert.Throws<ObjectDisposedException>(() => original.BeginEdit());
            await ExpectFailure<InvalidOperationException>(
                repository.RecordAsync(GamePlayerProgressIntegrationTests.CompletedMission()));
            await ExpectFailure<InvalidOperationException>(editor.ReadAsync(default));
            Assert.That((await _context.Owner.CommitAsync(_context.Owner.Session, stale, true)).Status,
                Is.EqualTo(PlayerProgressCommitStatus.StaleDraft));
            await ChangeRuntimeAsync(24);
            await _flow.SwitchProfileAsync(_routes, original.Profile);
            AssertSequence(9);
            await _flow.SwitchProfileAsync(_routes, _target);
            AssertSequence(24);
        }

        [Test]
        public async Task SwitchProfileAsync_WhenTargetMissing_DoesNotCreateDefaultsOrCloseOriginal()
        {
            PlayerProgressSession original = _context.Owner.Session;
            PlayerProgressProfile missing = new PlayerProgressProfile(
                "sandbox", "test-authority", "missing", PlayerProgressProfileKind.Player);
            await ExpectFailure<InvalidOperationException>(_flow.SwitchProfileAsync(_routes, missing));
            Assert.That(await _context.Legacy.ExistsAsync(missing.StorageKey), Is.False);
            AssertOriginal(original);
            Assert.That(_context.Save.WriteCount, Is.Zero);
        }

        [Test]
        public async Task SwitchProfileAsync_WhenTargetJournalInvalid_KeepsOriginal()
        {
            await _context.Legacy.SaveAsync(_target.StorageKey, "not a progress journal");
            PlayerProgressSession original = _context.Owner.Session;
            await ExpectFailure<InvalidOperationException>(_flow.SwitchProfileAsync(_routes, _target));
            AssertOriginal(original);
            Assert.That(_context.Save.WriteCount, Is.Zero);
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task SwitchProfileAsync_WhenSameProfileOrWrongEnvironment_RejectsBeforeWriting(bool same)
        {
            PlayerProgressSession original = _context.Owner.Session;
            PlayerProgressProfile target = same ? original.Profile : new PlayerProgressProfile(
                "production", _target.Authority, _target.SubjectId, _target.Kind);
            await ExpectFailure<InvalidOperationException>(_flow.SwitchProfileAsync(_routes, target));
            AssertOriginal(original);
            Assert.That(_context.Save.WriteCount, Is.Zero);
        }

        [Test]
        public async Task SwitchProfileAsync_WhenOldSaveFails_PreservesDirtyStateAndAllowsRetry()
        {
            PlayerProgressSession original = _context.Owner.Session;
            await ChangeRuntimeAsync(8);
            _context.Save.FailWrites = true;
            await ExpectFailure<IOException>(_flow.SwitchProfileAsync(_routes, _target));
            AssertOriginal(original);
            Assert.That(original.IsDirty, Is.True);
            _context.Save.FailWrites = false;
            await _flow.SwitchProfileAsync(_routes, _target);
            AssertSequence(20);
            await _flow.SwitchProfileAsync(_routes, original.Profile);
            AssertSequence(8);
        }

        [Test]
        public async Task SwitchProfileAsync_WhenCancelledBeforeTeardown_RestoresOriginalAndReleasesTarget()
        {
            PlayerProgressSession original = _context.Owner.Session;
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                _routes.AfterPrepare = source.Cancel;
                await ExpectFailure<OperationCanceledException>(
                    _flow.SwitchProfileAsync(_routes, _target, source.Token));
            }
            AssertOriginal(original);
            _routes.AfterPrepare = null;
            await _flow.SwitchProfileAsync(_routes, _target);
            AssertSequence(20);
        }

        [Test]
        public async Task SwitchProfileAsync_WhenOperationPending_DrainsBeforeClosingAndRefusesOtherRequests()
        {
            PlayerProgressSession original = _context.Owner.Session;
            GamePlayerProgressService.Operation operation = _context.Owner.AcquireOperation(original);
            Task switching = _flow.SwitchProfileAsync(_routes, _target);
            try
            {
                Assert.That(switching.IsCompleted, Is.False);
                Assert.Throws<InvalidOperationException>(() => _context.Owner.AcquireOperation(original));
                await ExpectFailure<InvalidOperationException>(_flow.LoadSavedAsync(_routes));
                await ExpectFailure<InvalidOperationException>(_flow.SwitchProfileAsync(_routes, _target));
                PlayerProgressDraft draft = original.BeginEdit();
                draft.Set(MissionProgressDefinitions.Results, new MissionResultData { LastSequence = 11 });
                Assert.That((await operation.CommitAsync(draft, true, default)).Success, Is.True);
            }
            finally
            {
                operation.Dispose();
            }
            await switching;
            AssertSequence(20);
            await _flow.SwitchProfileAsync(_routes, original.Profile);
            AssertSequence(11);
        }

        [Test]
        public async Task SwitchProfileAsync_WhenRouteEntryFails_RetryReusesTargetWithoutWritingTwice()
        {
            _routes.FailEntry = true;
            await ExpectFailure<InvalidOperationException>(_flow.SwitchProfileAsync(_routes, _target));
            PlayerProgressSession target = _context.Owner.Session;
            Assert.That(target.Profile.StorageKey, Is.EqualTo(_target.StorageKey));
            Assert.That(_context.Owner.CanEditData, Is.False);
            int writes = _context.Save.WriteCount;
            await ExpectFailure<InvalidOperationException>(_flow.SwitchProfileAsync(_routes, _target));
            _routes.FailEntry = false;
            await _flow.RetryAsync();
            Assert.That(_context.Owner.Session, Is.SameAs(target));
            Assert.That(_routes.ReplaceCount, Is.EqualTo(1));
            Assert.That(_context.Save.WriteCount, Is.EqualTo(writes));
            Assert.That(_context.Owner.CanEditData, Is.True);
        }

        [Test]
        public async Task SwitchProfileAsync_WhenCallerCancelsAfterTeardown_CompletesHandoff()
        {
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                _routes.BeforeReplace = source.Cancel;
                await _flow.SwitchProfileAsync(_routes, _target, source.Token);
            }
            AssertSequence(20);
            Assert.That(_flow.HasPendingReload, Is.False);
        }

        [Test]
        public async Task ShutdownAsync_WhenTargetStaged_ClosesBothWithoutPublishingTarget()
        {
            PlayerProgressSession original = _context.Owner.Session;
            GamePlayerProgressService.Reload reload =
                await _context.Owner.PrepareReloadAsync(_target, default);
            PlayerProgressSession staged = reload.TargetSession;
            Assert.That(_context.Owner.IsOpen, Is.False);
            await _context.Owner.ShutdownAsync();
            Assert.Throws<ObjectDisposedException>(() => original.BeginEdit());
            Assert.Throws<ObjectDisposedException>(() => staged.BeginEdit());
            Assert.That(_context.Owner.IsOpen, Is.False);
            Assert.That(_context.Editors.Find(MissionProgressDefinitions.Results.Id), Is.Null);
        }

        [Test]
        public async Task ShutdownAsync_WhenTargetRouteRecoveryPending_ClosesNewOwner()
        {
            _routes.FailEntry = true;
            await ExpectFailure<InvalidOperationException>(_flow.SwitchProfileAsync(_routes, _target));
            PlayerProgressSession target = _context.Owner.Session;
            await _context.Owner.ShutdownAsync();
            Assert.Throws<ObjectDisposedException>(() => target.BeginEdit());
            Assert.That(_context.Owner.IsOpen, Is.False);
        }

        private async Task ChangeRuntimeAsync(long sequence)
        {
            PlayerProgressSession session = _context.Owner.Session;
            PlayerProgressDraft draft = session.BeginEdit();
            draft.Set(MissionProgressDefinitions.Results, new MissionResultData { LastSequence = sequence });
            Assert.That((await _context.Owner.CommitAsync(session, draft, false)).Success, Is.True);
        }

        private void AssertSequence(long expected)
        {
            Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence,
                Is.EqualTo(expected));
        }

        private void AssertOriginal(PlayerProgressSession original)
        {
            Assert.That(_context.Owner.Session, Is.SameAs(original));
            Assert.That(_context.Owner.CanEditData, Is.True);
            Assert.That(_context.Editors.Find(MissionProgressDefinitions.Results.Id), Is.Not.Null);
            Assert.That(_flow.HasPendingReload, Is.False);
            Assert.That(_routes.ReplaceCount, Is.Zero);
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
