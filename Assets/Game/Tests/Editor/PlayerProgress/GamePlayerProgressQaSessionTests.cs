using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using Game.Gameplay;
using Game.Persistent;
using Game.Settings;
using NUnit.Framework;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.PlayerProgress.Tests
{
    public sealed class GamePlayerProgressQaSessionTests
    {
        private GamePlayerProgressIntegrationTests.Context _context;
        private GamePlayerProgressLoadFlow _flow;
        private GamePlayerProgressQaSessionService _qa;
        private Routes _routes;
        private PlayerProgressProfile _source;
        private PlayerProgressSnapshot _snapshot;

        [SetUp]
        public async Task SetUp()
        {
            _context = await GamePlayerProgressIntegrationTests.Context.CreateAsync(rememberSelection: true,
                configure: catalog => catalog.Register(GameSettingsProgressDefinition.Definition, editable: false));
            await _context.SeedAsync(9);
            PlayerProgressDraft settings = _context.Owner.Session.BeginEdit();
            settings.Set(GameSettingsProgressDefinition.Definition, new GameSettingsProgressDefinition
            {
                HasValue = true,
                Value = new GameSettingsData
                {
                    LanguageCode = "en", QualityPresetId = "balanced", MasterVolume = 0.4f,
                    MusicVolume = 0.5f, SoundVolume = 0.6f, VibrationEnabled = false
                }
            });
            Assert.That((await _context.Owner.CommitAsync(_context.Owner.Session, settings, true)).Success, Is.True);
            _snapshot = _context.Owner.Session.DurableCheckpoint.Snapshot;
            await _context.SeedAsync(3);
            settings = _context.Owner.Session.BeginEdit();
            settings.Set(GameSettingsProgressDefinition.Definition, new GameSettingsProgressDefinition
            {
                HasValue = true,
                Value = new GameSettingsData
                {
                    LanguageCode = "ja", QualityPresetId = "high", MasterVolume = 0.8f,
                    MusicVolume = 0.9f, SoundVolume = 1f, VibrationEnabled = true
                }
            });
            Assert.That((await _context.Owner.CommitAsync(_context.Owner.Session, settings, true)).Success, Is.True);
            _source = new PlayerProgressProfile("provider-environment", "provider", "qa-source",
                PlayerProgressProfileKind.Player);
            _flow = new GamePlayerProgressLoadFlow(_context.Owner);
            _qa = new GamePlayerProgressQaSessionService(_context.Owner, _flow);
            _routes = new Routes();
        }

        [TearDown]
        public async Task TearDown()
        {
            _context.Save.FailWrites = false;
            await _qa.ShutdownAsync();
            await _context.DisposeAsync();
        }

        [Test]
        public async Task EnterAndExit_WhenCopyEdited_RestoresOriginalCheckpointThroughRoute()
        {
            PlayerProgressProfile original = _context.Owner.Session.Profile;
            await _qa.EnterAsync(_routes, _source, _snapshot);
            Assert.That(_qa.IsActive, Is.True);
            Assert.That(_context.Owner.Session.Profile.Kind, Is.EqualTo(PlayerProgressProfileKind.QaCopy));
            Assert.That(_context.Owner.Session.Profile.StorageKey, Is.Not.EqualTo(_source.StorageKey));
            Assert.That(_context.Owner.Session.Profile.StorageKey, Is.Not.EqualTo(original.StorageKey));
            Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence, Is.EqualTo(9));
            GameSettingsData copiedSettings =
                _context.Owner.Session.Read(GameSettingsProgressDefinition.Definition).Value;
            Assert.That(copiedSettings.LanguageCode, Is.EqualTo("en"));
            Assert.That(copiedSettings.MasterVolume, Is.EqualTo(0.4f));
            Assert.That(copiedSettings.VibrationEnabled, Is.False);
            await _context.SeedAsync(22);
            await _qa.ExitAsync(_routes);
            Assert.That(_qa.IsActive, Is.False);
            Assert.That(_context.Owner.Session.Profile.StorageKey, Is.EqualTo(original.StorageKey));
            Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence, Is.EqualTo(3));
            GameSettingsData originalSettings =
                _context.Owner.Session.Read(GameSettingsProgressDefinition.Definition).Value;
            Assert.That(originalSettings.LanguageCode, Is.EqualTo("ja"));
            Assert.That(originalSettings.MasterVolume, Is.EqualTo(0.8f));
            Assert.That(originalSettings.VibrationEnabled, Is.True);
            Assert.That(_routes.Replacements, Is.EqualTo(2));
            await _qa.ExitAsync(_routes);
            Assert.That(_routes.Replacements, Is.EqualTo(2));
            Assert.That(_qa.SourceProfile, Is.Null);
        }

        [Test]
        public async Task Startup_WhenQaReceiptRemains_ReturnsPreviousProfileWithoutOpeningCopy()
        {
            string original = _context.Owner.Session.Profile.StorageKey;
            await _qa.EnterAsync(_routes, _source, _snapshot);
            // Simulate process restart without QA shutdown: the persisted receipt carries return ownership.
            await _context.RestartAsync();
            Assert.That(_context.Owner.Session.Profile.StorageKey, Is.EqualTo(original));
            Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence, Is.EqualTo(3));
        }

        [Test]
        public async Task Enter_WhenBackupWriteFails_KeepsOriginalEditableAndAllowsRetry()
        {
            PlayerProgressSession original = _context.Owner.Session;
            _context.Save.FailWrites = true;
            Assert.That(await FailureAsync(_qa.EnterAsync(_routes, _source, _snapshot)), Is.TypeOf<IOException>());
            Assert.That(_context.Owner.Session, Is.SameAs(original));
            Assert.That(_context.Owner.CanEditData, Is.True);
            Assert.That(_qa.SourceProfile, Is.Null);
            _context.Save.FailWrites = false;
            await _qa.EnterAsync(_routes, _source, _snapshot);
            Assert.That(_qa.IsActive, Is.True);
        }

        [Test]
        public async Task Enter_WhenCanceledBeforeRouteCommit_RestoresOriginalAndClearsCopyIntent()
        {
            PlayerProgressSession original = _context.Owner.Session;
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                _routes.AfterPrepare = cancellation.Cancel;
                Assert.That(await FailureAsync(_qa.EnterAsync(_routes, _source, _snapshot, cancellation.Token)),
                    Is.InstanceOf<OperationCanceledException>());
            }
            Assert.That(_context.Owner.Session, Is.SameAs(original));
            Assert.That(_context.Owner.CanEditData, Is.True);
            Assert.That(_qa.HasPendingReload, Is.False);
            Assert.That(_qa.SourceProfile, Is.Null);
        }

        [Test]
        public async Task Enter_WhenInitEntryFails_RetryUsesAlreadyImportedCopy()
        {
            _routes.FailEntry = true;
            await FailureAsync(_qa.EnterAsync(_routes, _source, _snapshot));
            PlayerProgressSession imported = _context.Owner.Session;
            Assert.That(_qa.HasPendingReload, Is.True);
            Assert.That(_context.Owner.CanEditData, Is.False);
            _routes.FailEntry = false;
            await _qa.RetryAsync();
            Assert.That(_context.Owner.Session, Is.SameAs(imported));
            Assert.That(_qa.IsActive, Is.True);
            Assert.That(_routes.Replacements, Is.EqualTo(1));
        }

        [Test]
        public async Task Exit_WhenInitEntryFails_RetryCompletesReturnAndClearsSource()
        {
            await _qa.EnterAsync(_routes, _source, _snapshot);
            _routes.FailEntry = true;
            await FailureAsync(_qa.ExitAsync(_routes));
            Assert.That(_qa.HasPendingReload, Is.True);
            _routes.FailEntry = false;
            await _qa.RetryAsync();
            Assert.That(_qa.HasPendingReload, Is.False);
            Assert.That(_qa.SourceProfile, Is.Null);
            Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence, Is.EqualTo(3));
        }

        [Test]
        public async Task Exit_WhenAccountChanged_DoesNotReplaceTheNewAccount()
        {
            await _qa.EnterAsync(_routes, _source, _snapshot);
            PlayerProgressProfile other = await _context.SeedOtherProfileAsync(31);
            await _flow.SwitchProfileAsync(_routes, other);
            int replacements = _routes.Replacements;
            await _qa.ExitAsync(_routes);
            Assert.That(_routes.Replacements, Is.EqualTo(replacements));
            Assert.That(_qa.SourceProfile, Is.Null);
            await _qa.EnterAsync(_routes, _source, _snapshot);
            await _qa.ExitAsync(_routes);
            await _qa.ShutdownAsync();
            Assert.That(_context.Owner.Session.Profile.StorageKey, Is.EqualTo(other.StorageKey));
            Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence, Is.EqualTo(31));
        }

        [Test]
        public async Task Enter_WhenSnapshotMalformed_RejectsBeforeChangingOriginal()
        {
            PlayerProgressSession original = _context.Owner.Session;
            PlayerProgressSnapshot invalid = new PlayerProgressSnapshot(Guid.NewGuid().ToString("N"),
                new[] { new PlayerProgressSection(MissionProgressDefinitions.Results.Id, 1, new byte[] { 1 }) });
            await FailureAsync(_qa.EnterAsync(_routes, _source, invalid));
            Assert.That(_context.Owner.Session, Is.SameAs(original));
            Assert.That(_context.Owner.CanEditData, Is.True);
            Assert.That(_routes.Replacements, Is.Zero);
        }

        [Test]
        public async Task Shutdown_WhenRouteReenters_DrainsTransitionAndRestoresStartupIntent()
        {
            string original = _context.Owner.Session.Profile.StorageKey;
            Task close = null;
            bool completedInCallback = true;
            _routes.AfterPrepare = () =>
            {
                close = _qa.ShutdownAsync().AsTask();
                completedInCallback = close.IsCompleted;
            };

            await _qa.EnterAsync(_routes, _source, _snapshot);
            Assert.That(close, Is.Not.Null);
            await close;
            Assert.That(completedInCallback, Is.False);
            Assert.That(_qa.SourceProfile, Is.Null);
            await _context.RestartAsync();
            Assert.That(_context.Owner.Session.Profile.StorageKey, Is.EqualTo(original));
        }

        private static async Task<Exception> FailureAsync(Task task)
        {
            try
            {
                await task;
            }
            catch (Exception error)
            {
                return error;
            }
            Assert.Fail("Expected operation failure.");
            return null;
        }

        private sealed class Routes : IApplicationRouteRestart
        {
            private Func<CancellationToken, UniTask> _replace;
            internal Action AfterPrepare;
            internal bool FailEntry;
            internal int Replacements;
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
                    await _replace(CancellationToken.None);
                    _replace = null;
                    Replacements++;
                }
                if (FailEntry)
                {
                    throw new InvalidOperationException("Expected Init entry failure.");
                }
                IsRestartPending = false;
            }
        }
    }
}
