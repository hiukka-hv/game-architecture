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
    public sealed class SaveReadContractTests
    {
        private const string SaveKey = "read_contract";
        private IApplication _application;
        private RecordingStorage _storage;
        private ControlledSerializer _serializer;
        private ISaveService _save;
        private IVersionedSaveService _versioned;

        [SetUp]
        public void SetUp()
        {
            _storage = new RecordingStorage();
            _serializer = new ControlledSerializer();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<ISaveStorage>(_storage);
            builder.Services.AddSingleton<ISaveSerializer>(_serializer);
            new SaveModule().ConfigureServices(builder.Services);
            _application = builder.Build();
            _save = _application.Services.GetRequiredService<ISaveService>();
            _versioned = _application.Services.GetRequiredService<IVersionedSaveService>();
        }

        [TearDown]
        public void TearDown()
        {
            _application?.Dispose();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task TryLoad_WhenMissing_ReturnsNotFoundWithoutMutation(bool versioned)
        {
            Assert.That(await ReadStatus(versioned), Is.EqualTo("NotFound"));
            Assert.That(_serializer.ReadCount, Is.Zero);
            AssertReadOnly();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task TryLoad_WhenAlreadyCanceled_DoesNotCallStorage(bool versioned)
        {
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                cancellation.Cancel();
                await ExpectCancellation(() => ReadStatus(versioned, cancellation.Token));
            }
            Assert.That(_storage.ReadCount, Is.Zero);
            Assert.That(_serializer.ReadCount, Is.Zero);
            AssertReadOnly();
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public async Task TryLoad_WhenCanceledDuringRead_DoesNotDeserializeAndCanRetry(
            bool versioned, bool found)
        {
            byte[] data = found ? Encoding.UTF8.GetBytes("{\"Value\":17}") : null;
            _storage.Data = data;
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                _storage.ReadGate = new TaskCompletionSource<byte[]>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                Task<string> read = ReadStatus(versioned, cancellation.Token);
                Assert.That(_storage.ReadCount, Is.EqualTo(1));
                cancellation.Cancel();
                _storage.ReadGate.SetResult(data);
                await ExpectCancellation(() => read);
            }
            Assert.That(_serializer.ReadCount, Is.Zero);
            Assert.That(_storage.Data, Is.SameAs(data));
            _storage.ReadGate = null;
            Assert.That(await ReadStatus(versioned), Is.EqualTo(found ? "Succeeded" : "NotFound"));
            AssertReadOnly();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task TryLoad_WhenSerializerReturnsNull_ReturnsCorruptedAndCanRetry(bool versioned)
        {
            _storage.Data = Encoding.UTF8.GetBytes("{\"Value\":17}");
            byte[] original = _storage.Data;
            _serializer.ReturnNull = true;
            Assert.That(await ReadStatus(versioned), Is.EqualTo("Corrupted"));
            Assert.That(_storage.Data, Is.SameAs(original));
            _serializer.ReturnNull = false;
            Assert.That(await ReadStatus(versioned), Is.EqualTo("Succeeded"));
            AssertReadOnly();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task TryLoad_WhenSerializerRejectsData_ReturnsCorrupted(bool versioned)
        {
            _storage.Data = new byte[] { 1 };
            _serializer.Failure = new InvalidOperationException("Invalid payload");
            Assert.That(await ReadStatus(versioned), Is.EqualTo("Corrupted"));
            AssertReadOnly();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task TryLoad_WhenStorageFails_PropagatesAndCanRetry(bool versioned)
        {
            InvalidOperationException failure = new InvalidOperationException("Storage unavailable");
            _storage.Failure = failure;
            Exception observed = null;
            try
            {
                await ReadStatus(versioned);
            }
            catch (InvalidOperationException exception)
            {
                observed = exception;
            }
            Assert.That(observed, Is.SameAs(failure));
            _storage.Failure = null;
            Assert.That(await ReadStatus(versioned), Is.EqualTo("NotFound"));
            AssertReadOnly();
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public async Task VersionedRead_WhenFormatSupported_PreservesMigrationAndStoredBytes(int format)
        {
            if (format == 0)
            {
                _storage.Data = Encoding.UTF8.GetBytes("{\"Value\":17}");
            }
            else if (format == 1)
            {
                string payload = Convert.ToBase64String(Encoding.UTF8.GetBytes("{\"Value\":17}"));
                _storage.Data = Encoding.UTF8.GetBytes(
                    "{\"FormatVersion\":1,\"SchemaVersion\":0,\"Payload\":\"" + payload + "\"}");
            }
            else
            {
                await _versioned.SaveAsync(SaveKey, new SavedValue { Value = 17 }, 0);
            }
            _storage.WriteCount = 0;
            byte[] original = _storage.Data;
            ISaveMigrationRegistry migrations =
                _application.Services.GetRequiredService<ISaveMigrationRegistry>();
            migrations.Register<SavedValue>(0, 1, value => new SavedValue { Value = value.Value + 1 });
            VersionedSaveLoadResult<SavedValue> result =
                await _versioned.TryLoadAsync<SavedValue>(SaveKey, 1);
            Assert.That(result.Status, Is.EqualTo(VersionedSaveLoadStatus.Succeeded));
            Assert.That(result.Value.Value, Is.EqualTo(18));
            Assert.That(result.WasMigrated, Is.True);
            Assert.That(result.StoredSchemaVersion, Is.Zero);
            Assert.That(result.TargetSchemaVersion, Is.EqualTo(1));
            Assert.That(_storage.Data, Is.SameAs(original));
            AssertReadOnly();
        }

        private async Task<string> ReadStatus(bool versioned, CancellationToken token = default)
        {
            if (versioned)
            {
                return (await _versioned.TryLoadAsync<SavedValue>(SaveKey, 0, token)).Status.ToString();
            }
            return (await _save.TryLoadAsync<SavedValue>(SaveKey, token)).Status.ToString();
        }

        private void AssertReadOnly()
        {
            Assert.That(_storage.WriteCount, Is.Zero);
            Assert.That(_storage.DeleteCount, Is.Zero);
        }

        private static async Task ExpectCancellation(Func<Task> operation)
        {
            bool canceled = false;
            try
            {
                await operation();
            }
            catch (OperationCanceledException)
            {
                canceled = true;
            }
            Assert.That(canceled, Is.True);
        }

        [Serializable]
        private sealed class SavedValue
        {
            public int Value;
        }

        private sealed class ControlledSerializer : ISaveSerializer
        {
            public bool ReturnNull;
            public Exception Failure;
            public int ReadCount;

            public byte[] Serialize<TValue>(TValue value)
                => Encoding.UTF8.GetBytes(UnityEngine.JsonUtility.ToJson(value));

            public TValue Deserialize<TValue>(byte[] data)
            {
                ReadCount++;
                if (Failure != null)
                {
                    throw Failure;
                }
                return ReturnNull ? default :
                    UnityEngine.JsonUtility.FromJson<TValue>(Encoding.UTF8.GetString(data));
            }
        }

        private sealed class RecordingStorage : ISaveStorage
        {
            public byte[] Data;
            public Exception Failure;
            public TaskCompletionSource<byte[]> ReadGate;
            public int ReadCount;
            public int WriteCount;
            public int DeleteCount;

            public Task<byte[]> TryReadAsync(string key, CancellationToken token = default)
            {
                ReadCount++;
                if (Failure != null)
                {
                    return Task.FromException<byte[]>(Failure);
                }
                return ReadGate?.Task ?? Task.FromResult(Data);
            }

            public Task<byte[]> ReadAsync(string key, CancellationToken token = default)
                => TryReadAsync(key, token);

            public Task WriteAsync(string key, byte[] data, CancellationToken token = default)
            {
                WriteCount++;
                Data = data;
                return Task.CompletedTask;
            }

            public Task<bool> ExistsAsync(string key, CancellationToken token = default)
                => Task.FromResult(Data != null);

            public Task DeleteAsync(string key, CancellationToken token = default)
            {
                DeleteCount++;
                Data = null;
                return Task.CompletedTask;
            }

            public Task DeleteAllAsync(CancellationToken token = default)
                => DeleteAsync(string.Empty, token);
        }
    }
}
