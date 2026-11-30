using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using Game.Configuration;
using UnityEngine;
using Game.Gameplay;
using Game.Persistent;
using Game.PlayerProgress.Tests;
using NUnit.Framework;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.Debugging.Tests
{
    public sealed class PlayerProgressDebugPageProviderTests
    {
        private GamePlayerProgressIntegrationTests.Context _context;
        private PageServices _services;
        private PlayerProgressDebugPageProvider _provider;
        private DebugPage _page;

        [SetUp]
        public async Task SetUp()
        {
            _context = await GamePlayerProgressIntegrationTests.Context.CreateAsync();
            _services = new PageServices(_context);
            _provider = new PlayerProgressDebugPageProvider(new DebugServiceAccessor(_services, _services));
            _page = _provider.CreatePage();
        }

        [TearDown]
        public async Task TearDown()
        {
            await _services.Lookup.ShutdownAsync();
            await _services.Qa.ShutdownAsync();
            if (_services.RoutingConfig != null)
            {
                UnityEngine.Object.DestroyImmediate(_services.RoutingConfig);
            }
            if (_services.Routes != null)
            {
                UnityEngine.Object.DestroyImmediate(_services.Routes.CurrentRoute);
            }
            await _context.DisposeAsync();
        }

        [Test]
        public void CreatePage_WhenRegistered_SeparatesWholeProgressFromDataEditing()
        {
            Assert.That(_provider.Group, Is.EqualTo(DebugPageGroup.Modules));
            DebugPage data = new SaveDataDebugPageProvider(
                new DebugServiceAccessor(_services, _services), _context.Editors).CreatePage();
            Assert.That(Find(data, "Apply"), Is.Not.Null);
            Assert.That(Find(data, "Apply & Save"), Is.Not.Null);
            Assert.That(Find(data, "Load saved progress"), Is.Null);
            Assert.That(Find(data, "Retry progress load"), Is.Null);
            Assert.That(Find(data, "Import old local mission data"), Is.Null);
            Assert.That(Find(_page, "Save local").VisibleWhen(), Is.True);
            Assert.That(Find(_page, "Load local").VisibleWhen(), Is.False,
                "Loading must remain unavailable without an active route/restart capability.");
            Assert.That(Find(_page, "Retry Load").VisibleWhen(), Is.False);
            StringAssert.Contains(_context.Owner.Session.Profile.SubjectId,
                ((DebugValue)Find(_page, "Profile")).GetValue());
        }

        [TestCase("menu")]
        [TestCase("home")]
        public async Task ImportOldData_UsesConfiguredInitialRouteAndProgressEligibility(string routeId)
        {
            _services.EnableLegacyImport(routeId);
            await _context.Legacy.SaveAsync(MissionLegacyProgressImporter.ResultKey,
                new MissionResultData { LastSequence = 3 });

            var import = (DebugButton)Find(_page, "Import old data");
            Assert.That(import.VisibleWhen(), Is.True);
            await import.ExecuteAsync();

            Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence, Is.EqualTo(3));
            Assert.That(import.VisibleWhen(), Is.False);
        }

        [Test]
        public async Task SaveLocal_WhenRuntimeDirty_PersistsWithoutReplacingSession()
        {
            PlayerProgressSession original = _context.Owner.Session;
            PlayerProgressDraft draft = original.BeginEdit();
            draft.Set(MissionProgressDefinitions.Results, new MissionResultData { LastSequence = 12 });
            Assert.That((await _context.Owner.CommitAsync(original, draft, false)).Success, Is.True);
            Assert.That(((DebugValue)Find(_page, "Unsaved changes")).GetValue(), Is.EqualTo("Yes"));
            await ((DebugButton)Find(_page, "Save local")).ExecuteAsync();
            Assert.That(_context.Owner.Session, Is.SameAs(original));
            Assert.That(((DebugValue)Find(_page, "Unsaved changes")).GetValue(), Is.EqualTo("No"));
            Assert.That(((DebugValue)Find(_page, "Result")).GetValue(), Is.EqualTo("Progress saved locally."));
            await _context.ReopenAsync();
            Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence, Is.EqualTo(12));
        }

        [Test]
        public async Task SaveLocal_WhenProduction_HidesAndRejectsDirectInvocation()
        {
            _services.Options = new GameRuntimeOptions(GameRuntimeMode.Production, true, true);
            Assert.That(Find(_page, "Save local").VisibleWhen(), Is.False);
            await ExpectFailure<InvalidOperationException>(
                ((DebugButton)Find(_page, "Save local")).ExecuteAsync());
            Assert.That(_context.Save.WriteCount, Is.Zero);
        }

        [Test]
        public async Task SaveLocal_WhenStorageFails_ShowsErrorAndAllowsRetry()
        {
            PlayerProgressDraft draft = _context.Owner.Session.BeginEdit();
            draft.Set(MissionProgressDefinitions.Results, new MissionResultData { LastSequence = 4 });
            await _context.Owner.CommitAsync(_context.Owner.Session, draft, false);
            _context.Save.FailWrites = true;
            await ExpectFailure<IOException>(((DebugButton)Find(_page, "Save local")).ExecuteAsync());
            StringAssert.Contains("Expected local storage failure",
                ((DebugValue)Find(_page, "Result")).GetValue());
            Assert.That(_context.Owner.Session.IsDirty, Is.True);
            Assert.That(Find(_page, "Save local").VisibleWhen(), Is.True);
            _context.Save.FailWrites = false;
            await ((DebugButton)Find(_page, "Save local")).ExecuteAsync();
            Assert.That(_context.Owner.Session.IsDirty, Is.False);
        }

        [Test]
        public async Task SaveLocal_WhenReloadPrepared_HidesAndRejectsWritesUntilCancelled()
        {
            GamePlayerProgressService.Reload reload = await _context.Owner.PrepareReloadAsync(default);
            int writes = _context.Save.WriteCount;
            try
            {
                Assert.That(Find(_page, "Save local").VisibleWhen(), Is.False);
                await ExpectFailure<InvalidOperationException>(
                    ((DebugButton)Find(_page, "Save local")).ExecuteAsync());
                Assert.That(_context.Save.WriteCount, Is.EqualTo(writes));
            }
            finally
            {
                await _context.Owner.CancelReloadAsync(reload);
            }
            Assert.That(Find(_page, "Save local").VisibleWhen(), Is.True);
        }

        [Test]
        public async Task PlayerLookup_WhenAlternateCloud_RequiresSelectionAndRestoresOriginalViaInit()
        {
            await _context.SeedAsync(9);
            PlayerProgressSnapshot source = _context.Owner.Session.DurableCheckpoint.Snapshot;
            await _context.SeedAsync(3);
            _services.EnableLookup(source);
            ((DebugTextField)Find(_page, "Player ID")).SetValue("remote-player");
            await ((DebugButton)Find(_page, "Fetch player data")).ExecuteAsync();
            Assert.That(Find(_page, "Use player copy").VisibleWhen(), Is.False);
            await ExpectFailure<InvalidOperationException>(
                ((DebugButton)Find(_page, "Use player copy")).ExecuteAsync());
            DebugChoice choice = (DebugChoice)Find(_page, "Player snapshot");
            Assert.That(choice.Options().Count, Is.EqualTo(2));
            choice.Select(1);
            Assert.That(Find(_page, "Use player copy").VisibleWhen(), Is.True);
            await ((DebugButton)Find(_page, "Use player copy")).ExecuteAsync();
            Assert.That(_context.Owner.Session.Profile.Kind, Is.EqualTo(PlayerProgressProfileKind.QaCopy));
            Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence, Is.EqualTo(9));
            Assert.That(_services.Routes.Restarts, Is.EqualTo(1));
            await ((DebugButton)Find(_page, "Exit player copy")).ExecuteAsync();
            Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence, Is.EqualTo(3));
            Assert.That(_services.Routes.Restarts, Is.EqualTo(2));
            ((DebugTextField)Find(_page, "Player ID")).SetValue("changed");
            Assert.That(Find(_page, "Use player copy").VisibleWhen(), Is.False);
            Assert.That(choice.Selected(), Is.Zero);
        }

        [Test]
        public async Task PlayerLookup_WhenDiagnosticsDisabled_HidesAndRejectsActions()
        {
            _services.Options = new GameRuntimeOptions(GameRuntimeMode.Production, true, true);
            Assert.That(Find(_page, "Player ID").VisibleWhen(), Is.False);
            await ExpectFailure<InvalidOperationException>(
                ((DebugButton)Find(_page, "Fetch player data")).ExecuteAsync());
        }

        private static DebugControl Find(DebugPage page, string label)
        {
            foreach (DebugControl control in page.Controls)
            {
                if (control.Label == label)
                {
                    return control;
                }
            }
            return null;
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

        private sealed class PageServices : ISharedServiceProvider
        {
            private readonly GamePlayerProgressIntegrationTests.Context _context;
            internal GameRuntimeOptions Options =
                new GameRuntimeOptions(GameRuntimeMode.Sandbox, true, true);

            internal readonly GamePlayerProgressQaLookupService Lookup = new GamePlayerProgressQaLookupService();
            internal readonly GamePlayerProgressLoadFlow Flow;
            internal readonly GamePlayerProgressQaSessionService Qa;
            internal Routes Routes;
            internal ApplicationRoutingConfig RoutingConfig;
            private PlayerProgressLegacyImport _legacyImport;

            internal void EnableLegacyImport(string routeId)
            {
                Routes = new Routes();
                var route = new UnityEditor.SerializedObject(Routes.CurrentRoute);
                route.FindProperty("id").stringValue = routeId;
                route.ApplyModifiedPropertiesWithoutUndo();
                RoutingConfig = ScriptableObject.CreateInstance<ApplicationRoutingConfig>();
                var routing = new UnityEditor.SerializedObject(RoutingConfig);
                routing.FindProperty("initialRoute").objectReferenceValue = Routes.CurrentRoute;
                routing.ApplyModifiedPropertiesWithoutUndo();

                _legacyImport = new PlayerProgressLegacyImport(
                    new IPlayerProgressLegacyImporter[] { new MissionLegacyProgressImporter() },
                    _context.Owner, _context.Legacy, _context.Save);
            }

            internal void EnableLookup(PlayerProgressSnapshot snapshot)
            {
                Routes = new Routes();
                Lookup.Configure(new AlternateProvider(snapshot));
            }

            internal PageServices(GamePlayerProgressIntegrationTests.Context context)
            {
                _context = context;
                Flow = new GamePlayerProgressLoadFlow(context.Owner);
                Qa = new GamePlayerProgressQaSessionService(context.Owner, Flow);
            }

            public object GetService(Type serviceType)
            {
                if (serviceType == typeof(ApplicationRoutingConfig))
                {
                    return RoutingConfig;
                }
                if (serviceType == typeof(PlayerProgressLegacyImport))
                {
                    return _legacyImport;
                }
                if (serviceType == typeof(GameRuntimeOptions))
                {
                    return Options;
                }
                if (serviceType == typeof(GamePlayerProgressService))
                {
                    return _context.Owner;
                }
                if (serviceType == typeof(GamePlayerProgressQaLookupService))
                {
                    return Lookup;
                }
                if (serviceType == typeof(GamePlayerProgressQaSessionService))
                {
                    return Qa;
                }
                if (serviceType == typeof(GamePlayerProgressLoadFlow))
                {
                    return Flow;
                }
                if (serviceType == typeof(IApplicationRouteRestart) || serviceType == typeof(IApplicationRouteNavigator))
                {
                    return Routes;
                }
                return null;
            }
        }

        private sealed class AlternateProvider : IPlayerProgressQaLookupProvider
        {
            private readonly PlayerProgressSnapshot _snapshot;
            internal AlternateProvider(PlayerProgressSnapshot snapshot)
            {
                _snapshot = snapshot;
            }
            public string ContextId => "custom-cloud-caller";
            public string UnavailableReason => string.Empty;
            public Task CloseAsync() => Task.CompletedTask;
            public Task<PlayerProgressCloudReadResult> FetchAsync(string playerId, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                PlayerProgressProfile source = new PlayerProgressProfile("test", "custom", playerId,
                    PlayerProgressProfileKind.Player);
                PlayerProgressCloudReference reference = new PlayerProgressCloudReference(source.StorageKey,
                    new string('a', 32), _snapshot.Id, new string('b', 64), "lock");
                return Task.FromResult(new PlayerProgressCloudReadResult(source,
                    PlayerProgressCloudReadStatus.ObservedCandidates, new[]
                    {
                        new PlayerProgressCloudCandidate(reference, new string('c', 32), _snapshot,
                            Array.Empty<PlayerProgressCloudReference>(), Array.Empty<PlayerProgressCloudReference>())
                    }));
            }
        }

        private sealed class Routes : IApplicationRouteRestart, IApplicationRouteNavigator
        {
            internal int Restarts;
            public ApplicationRoute CurrentRoute { get; } = ScriptableObject.CreateInstance<ApplicationRoute>();
            public bool IsNavigating => false;
            public bool IsRestartPending { get; private set; }
            public UniTask NavigateAsync(ApplicationRoute targetRoute, CancellationToken cancellationToken = default)
                => throw new InvalidOperationException("QA must restart through Init, not navigate to Menu.");
            public async UniTask RestartAsync(Func<CancellationToken, UniTask> prepare,
                Func<CancellationToken, UniTask> replaceSession, CancellationToken cancellationToken = default)
            {
                await prepare(cancellationToken);
                await replaceSession(cancellationToken);
                Restarts++;
            }
            public UniTask RetryRestartAsync(CancellationToken cancellationToken = default)
                => UniTask.CompletedTask;
        }
    }
}
