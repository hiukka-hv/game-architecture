using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Game.Configuration;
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

            internal PageServices(GamePlayerProgressIntegrationTests.Context context)
            {
                _context = context;
            }

            public object GetService(Type serviceType)
            {
                if (serviceType == typeof(GameRuntimeOptions))
                {
                    return Options;
                }
                if (serviceType == typeof(GamePlayerProgressService))
                {
                    return _context.Owner;
                }
                return null;
            }
        }
    }
}
