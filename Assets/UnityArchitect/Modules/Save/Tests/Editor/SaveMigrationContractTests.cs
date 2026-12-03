using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Platforms.Unity.Save.Tests
{
    public sealed class SaveMigrationContractTests
    {
        private IApplication _application;
        private ISaveMigrationRegistry _migrations;
        private IVersionedSaveService _save;
        private MemoryStorage _storage;

        [SetUp]
        public void SetUp()
        {
            _storage = new MemoryStorage();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<ISaveStorage>(_storage);
            builder.Services.AddSingleton<ISaveSerializer>(new JsonSerializer());
            builder.Modules.Add(new SaveModule());
            _application = builder.Build();
            _migrations = _application.Services.GetRequiredService<ISaveMigrationRegistry>();
            _save = _application.Services.GetRequiredService<IVersionedSaveService>();
        }

        [TearDown]
        public void TearDown() => _application?.Dispose();

        [TestCase(-1, 0)]
        [TestCase(0, -1)]
        [TestCase(int.MaxValue, int.MinValue)]
        [TestCase(int.MaxValue, int.MaxValue)]
        public void Register_WhenVersionOutOfRange_RejectsBeforeRegistration(int from, int to)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                _migrations.Register<Value>(from, to, value => value));
            Assert.DoesNotThrow(() => _migrations.Register<Value>(0, 1, value => value));
        }

        [TestCase(0, 0)]
        [TestCase(1, 0)]
        [TestCase(0, 2)]
        public void Register_WhenTransitionIsNotAdjacent_Rejects(int from, int to)
        {
            Assert.Throws<ArgumentException>(() => _migrations.Register<Value>(from, to, value => value));
        }

        [Test]
        public void Register_WhenNullOrDuplicate_PreservesTypeSpecificRegistration()
        {
            Assert.Throws<ArgumentNullException>(() => _migrations.Register<Value>(0, 1, null));
            _migrations.Register<Value>(0, 1, value => value);
            Assert.Throws<InvalidOperationException>(() => _migrations.Register<Value>(0, 1, value => value));
            Assert.DoesNotThrow(() => _migrations.Register<OtherValue>(0, 1, value => value));
        }

        [Test]
        public async Task Load_WhenAtLargestValidTransition_MigratesWithoutOverflow()
        {
            await Seed(int.MaxValue - 1);
            _migrations.Register<Value>(int.MaxValue - 1, int.MaxValue,
                value => new Value { Count = value.Count + 1 });
            VersionedSaveLoadResult<Value> result = await _save.TryLoadAsync<Value>("profile", int.MaxValue);
            Assert.That(result.Status, Is.EqualTo(VersionedSaveLoadStatus.Succeeded));
            Assert.That(result.Value.Count, Is.EqualTo(8));
            Assert.That(result.WasMigrated, Is.True);
            Assert.That(_storage.Writes, Is.Zero);
        }

        [Test]
        public async Task Load_WhenChainComplete_RunsInOrderWithoutRewritingStoredData()
        {
            await Seed(0);
            byte[] original = _storage.Data;
            _migrations.Register<Value>(1, 2, value => new Value { Count = value.Count * 3 });
            _migrations.Register<Value>(0, 1, value => new Value { Count = value.Count + 1 });
            VersionedSaveLoadResult<Value> result = await _save.TryLoadAsync<Value>("profile", 2);
            Assert.That(result.Status, Is.EqualTo(VersionedSaveLoadStatus.Succeeded));
            Assert.That(result.Value.Count, Is.EqualTo(24));
            Assert.That(result.StoredSchemaVersion, Is.Zero);
            Assert.That(result.TargetSchemaVersion, Is.EqualTo(2));
            Assert.That(_storage.Data, Is.SameAs(original));
            Assert.That(_storage.Writes, Is.Zero);
        }

        [Test]
        public async Task Load_WhenChainMissing_CanRetryAfterRegistrationWithoutWriting()
        {
            await Seed(0);
            byte[] original = _storage.Data;
            _migrations.Register<Value>(0, 1, value => new Value { Count = value.Count + 1 });
            Assert.That((await _save.TryLoadAsync<Value>("profile", 2)).Status,
                Is.EqualTo(VersionedSaveLoadStatus.MigrationMissing));
            _migrations.Register<Value>(1, 2, value => value);
            Assert.That((await _save.TryLoadAsync<Value>("profile", 2)).Value.Count, Is.EqualTo(8));
            Assert.That(_storage.Data, Is.SameAs(original));
            Assert.That(_storage.Writes, Is.Zero);
        }

        [Test]
        public async Task Load_WhenMigrationThrows_ReportsFailureAndStoredSchema()
        {
            await Seed(0);
            byte[] original = _storage.Data;
            _migrations.Register<Value>(0, 1, value => throw new NullReferenceException("controlled"));
            VersionedSaveLoadResult<Value> result = await _save.TryLoadAsync<Value>("profile", 1);
            Assert.That(result.Status, Is.EqualTo(VersionedSaveLoadStatus.MigrationFailed));
            Assert.That(result.StoredSchemaVersion, Is.Zero);
            Assert.That(_storage.Data, Is.SameAs(original));
            Assert.That(_storage.Writes, Is.Zero);
        }

        [Test]
        public async Task Load_WhenMigrationReturnsNull_ReportsFailureWithoutWriting()
        {
            await Seed(0);
            byte[] original = _storage.Data;
            _migrations.Register<Value>(0, 1, value => null);
            Assert.That((await _save.TryLoadAsync<Value>("profile", 1)).Status,
                Is.EqualTo(VersionedSaveLoadStatus.MigrationFailed));
            Assert.That(_storage.Data, Is.SameAs(original));
            Assert.That(_storage.Writes, Is.Zero);
        }

        [Test]
        public async Task Load_WhenStoredSchemaNewer_DoesNotRunMigrationOrWrite()
        {
            await Seed(2);
            byte[] original = _storage.Data;
            bool called = false;
            _migrations.Register<Value>(0, 1, value => { called = true; return value; });
            Assert.That((await _save.TryLoadAsync<Value>("profile", 1)).Status,
                Is.EqualTo(VersionedSaveLoadStatus.NewerSchema));
            Assert.That(called, Is.False);
            Assert.That(_storage.Data, Is.SameAs(original));
            Assert.That(_storage.Writes, Is.Zero);
        }

        private async Task Seed(int version)
        {
            await _save.SaveAsync("profile", new Value { Count = 7 }, version);
            _storage.Writes = 0;
        }

        [Serializable]
        private sealed class Value { public int Count; }
        private sealed class OtherValue { }

        private sealed class JsonSerializer : ISaveSerializer
        {
            public byte[] Serialize<T>(T value) => Encoding.UTF8.GetBytes(UnityEngine.JsonUtility.ToJson(value));
            public T Deserialize<T>(byte[] data)
                => UnityEngine.JsonUtility.FromJson<T>(Encoding.UTF8.GetString(data));
        }

        private sealed class MemoryStorage : ISaveStorage
        {
            public byte[] Data;
            public int Writes;
            public Task WriteAsync(string key, byte[] data, CancellationToken token = default)
            {
                Writes++;
                Data = data;
                return Task.CompletedTask;
            }
            public Task<byte[]> ReadAsync(string key, CancellationToken token = default) => Task.FromResult(Data);
            public Task<byte[]> TryReadAsync(string key, CancellationToken token = default) => Task.FromResult(Data);
            public Task<bool> ExistsAsync(string key, CancellationToken token = default)
                => Task.FromResult(Data != null);
            public Task DeleteAsync(string key, CancellationToken token = default) => throw new NotSupportedException();
            public Task DeleteAllAsync(CancellationToken token = default) => throw new NotSupportedException();
        }
    }
}
