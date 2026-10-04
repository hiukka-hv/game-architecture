using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using NUnit.Framework;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.PlayerProgress.Tests
{
    public sealed class GamePlayerProgressSelectionStoreTests
    {
        private GamePlayerProgressIntegrationTests.Context _context;
        private GamePlayerProgressSelectionStore _store;
        private PlayerProgressProfile _guest;

        [SetUp]
        public async Task SetUp()
        {
            _context = await GamePlayerProgressIntegrationTests.Context.CreateAsync(rememberSelection: true);
            _store = new GamePlayerProgressSelectionStore(_context.Save);
            _guest = _context.Owner.Session.Profile;
        }

        [TearDown]
        public async Task TearDown() => await _context.DisposeAsync();

        [Test]
        public async Task Read_WhenMissing_UsesExistingGuestIdentity()
        {
            Assert.That((await _store.ReadAsync(_guest)).StorageKey, Is.EqualTo(_guest.StorageKey));
        }

        [Test]
        public async Task Read_WhenRecreated_KeepsExactAccountAndSeparatesRuntimeContexts()
        {
            PlayerProgressProfile account = await _context.SeedOtherProfileAsync(8);
            await _store.WriteAsync(_guest, account);
            GamePlayerProgressSelectionStore recreated = new GamePlayerProgressSelectionStore(_context.Save);
            Assert.That((await recreated.ReadAsync(_guest)).StorageKey, Is.EqualTo(account.StorageKey));
            PlayerProgressProfile production = new PlayerProgressProfile("production", "local", _guest.SubjectId,
                PlayerProgressProfileKind.Guest);
            Assert.That((await recreated.ReadAsync(production)).StorageKey, Is.EqualTo(production.StorageKey));
            PlayerProgressProfile anotherInstall = new PlayerProgressProfile("sandbox", "local", "another",
                PlayerProgressProfileKind.Guest);
            Assert.That((await recreated.ReadAsync(anotherInstall)).StorageKey, Is.EqualTo(anotherInstall.StorageKey));
        }

        [Test]
        public async Task Restart_WhenSelectedAccountMissing_FailsWithoutCreatingDefaultOrChangingGuest()
        {
            await _context.SeedAsync(7);
            PlayerProgressProfile missing = new PlayerProgressProfile("environment", "authority", "missing",
                PlayerProgressProfileKind.Player);
            await _store.WriteAsync(_guest, missing);
            await ExpectFailureAsync<InvalidOperationException>(() => _context.RestartAsync());
            Assert.That(_context.Owner.IsOpen, Is.False);
            Assert.That((await _store.ReadAsync(_guest)).StorageKey, Is.EqualTo(missing.StorageKey));
        }

        [Test]
        public async Task Read_WhenRecordCorrupt_DoesNotFallBackToNewGuest()
        {
            await _context.Save.SaveAsync(_guest.StorageKey + "-selected-profile", new InvalidSelection(), 1);
            await ExpectFailureAsync<InvalidOperationException>(() => _store.ReadAsync(_guest));
        }

        [Test]
        public async Task Write_WhenPersistenceFails_PreservesPreviousSelection()
        {
            PlayerProgressProfile account = await _context.SeedOtherProfileAsync(8);
            await _store.WriteAsync(_guest, account);
            _context.Save.FailWrites = true;
            await ExpectFailureAsync<System.IO.IOException>(() => _store.WriteAsync(_guest, _guest));
            _context.Save.FailWrites = false;
            Assert.That((await _store.ReadAsync(_guest)).StorageKey, Is.EqualTo(account.StorageKey));
        }

        [Test]
        public async Task Read_WhenCancelled_DoesNotCreateSelection()
        {
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                source.Cancel();
                await ExpectFailureAsync<OperationCanceledException>(() => _store.ReadAsync(_guest, source.Token));
            }
        }

        private static async Task ExpectFailureAsync<TException>(Func<Task> action) where TException : Exception
        {
            try
            {
                await action();
            }
            catch (TException)
            {
                return;
            }
            Assert.Fail("Expected " + typeof(TException).Name);
        }

        [Serializable]
        private sealed class InvalidSelection
        {
            public string Scope = "wrong-context";
        }
    }
}
