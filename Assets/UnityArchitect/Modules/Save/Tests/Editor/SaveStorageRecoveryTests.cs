using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Platforms.Unity.Save.Tests
{
    public sealed class SaveStorageRecoveryTests
    {
        private SaveConfig _config;
        private string _directory;
        private IApplication _application;
        private ISaveStorage _storage;
        private ISaveInspection _inspection;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<SaveConfig>();
            SerializedObject serialized = new SerializedObject(_config);
            serialized.FindProperty("directoryName").stringValue = "save-recovery-test-" + Guid.NewGuid().ToString("N");
            serialized.ApplyModifiedPropertiesWithoutUndo();
            _directory = _config.ResolveDirectoryPath();
            Open();
        }

        [TearDown]
        public void TearDown()
        {
            _application?.Dispose();
            if (_directory != null && Directory.Exists(_directory))
            {
                Directory.Delete(_directory, true);
            }
            UnityEngine.Object.DestroyImmediate(_config);
        }

        [Test]
        public async Task List_WhenDirectoryMissing_DoesNotCreateIt()
        {
            Assert.That(await _inspection.ListKeysAsync(), Is.Empty);
            Assert.That(Directory.Exists(_directory), Is.False);
        }

        [Test]
        public async Task List_WhenBackupsExist_IncludesSortedUniqueKeysWithoutChangingFiles()
        {
            Seed("zeta", ".backup", 1);
            Seed("alpha", string.Empty, 2);
            Seed("alpha", ".backup", 3);
            Seed("orphan", ".tmp", 4);
            File.WriteAllText(Path.Combine(_directory, "notes.txt"), "unrelated");
            string[] before = Directory.GetFiles(_directory);
            Array.Sort(before, StringComparer.Ordinal);
            byte[][] bytes = Array.ConvertAll(before, File.ReadAllBytes);
            Assert.That(await _inspection.ListKeysAsync(), Is.EqualTo(new[] { "alpha", "zeta" }));
            string[] after = Directory.GetFiles(_directory);
            Array.Sort(after, StringComparer.Ordinal);
            Assert.That(after, Is.EqualTo(before));
            for (int index = 0; index < before.Length; index++)
            {
                Assert.That(File.ReadAllBytes(before[index]), Is.EqualTo(bytes[index]));
            }
            Assert.That(await _storage.ReadAsync("zeta"), Is.EqualTo(new byte[] { 1 }));
            Assert.That(File.Exists(FilePath("zeta") + ".backup"), Is.False);
        }

        [TestCase(false, true, true)]
        [TestCase(false, true, false)]
        [TestCase(true, true, true)]
        [TestCase(true, false, true)]
        [TestCase(false, false, true)]
        public async Task Read_WhenCommitRemnantsExist_RecoversOnlyCommittedBytes(
            bool destination, bool backup, bool temporary)
        {
            if (destination) { Seed("profile", string.Empty, 1); }
            if (backup) { Seed("profile", ".backup", 2); }
            if (temporary) { Seed("profile", ".tmp", 3); }
            byte[] result = await _storage.TryReadAsync("profile");
            if (destination || backup)
            {
                Assert.That(result, Is.EqualTo(new byte[] { destination ? (byte)1 : (byte)2 }));
            }
            else
            {
                Assert.That(result, Is.Null);
            }
            Assert.That(File.Exists(FilePath("profile") + ".backup"), Is.False);
            Assert.That(File.Exists(FilePath("profile") + ".tmp"), Is.False);
        }

        [Test]
        public async Task Write_WhenReplacing_ReopensExactCommittedBytes()
        {
            await _storage.WriteAsync("profile", new byte[] { 1 });
            Seed("profile", ".backup", 2);
            Seed("profile", ".tmp", 3);
            await _storage.WriteAsync("profile", new byte[] { 4, 5 });
            _application.Dispose();
            Open();
            Assert.That(await _storage.ReadAsync("profile"), Is.EqualTo(new byte[] { 4, 5 }));
            Assert.That(Directory.GetFiles(_directory), Has.Length.EqualTo(1));
        }

        [Test]
        public async Task Exists_WhenOnlyBackupRemains_RecoversIt()
        {
            Seed("profile", ".backup", 7);
            Assert.That(await _storage.ExistsAsync("profile"), Is.True);
            Assert.That(await _storage.ReadAsync("profile"), Is.EqualTo(new byte[] { 7 }));
        }

        [Test]
        public async Task Delete_WhenRemnantsExist_RemovesOnlyOwnedFiles()
        {
            Seed("profile", string.Empty, 1);
            Seed("profile", ".backup", 2);
            Seed("profile", ".tmp", 3);
            Seed("other", ".backup", 4);
            string unrelated = Path.Combine(_directory, "notes.txt");
            File.WriteAllText(unrelated, "keep");
            await _storage.DeleteAsync("profile");
            Assert.That(await _storage.TryReadAsync("profile"), Is.Null);
            Assert.That(await _inspection.ListKeysAsync(), Is.EqualTo(new[] { "other" }));
            await _storage.DeleteAllAsync();
            Assert.That(await _inspection.ListKeysAsync(), Is.Empty);
            Assert.That(Directory.GetFiles(_directory), Is.EqualTo(new[] { unrelated }));
        }

        [Test]
        public async Task Delete_WhenLegacyBackupExists_RemovesItWithTheSave()
        {
            Seed("profile", string.Empty, 1);
            Seed("profile", SaveConfig.LegacyBackupExtension, 2);
            Seed("other", SaveConfig.LegacyBackupExtension, 3);

            await _storage.DeleteAsync("profile");

            Assert.That(File.Exists(FilePath("profile") + SaveConfig.LegacyBackupExtension), Is.False);
            Assert.That(File.Exists(FilePath("other") + SaveConfig.LegacyBackupExtension), Is.True);

            await _storage.DeleteAllAsync();

            Assert.That(File.Exists(FilePath("other") + SaveConfig.LegacyBackupExtension), Is.False);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        public async Task Operations_WhenCanceledOrDisposed_RejectWithoutMutation(int operation)
        {
            Seed("profile", ".backup", 9);
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                cancellation.Cancel();
                await Expect<OperationCanceledException>(() => Invoke(operation, cancellation.Token));
            }
            Assert.That(File.ReadAllBytes(FilePath("profile") + ".backup"), Is.EqualTo(new byte[] { 9 }));
            Assert.That(File.Exists(FilePath("profile")), Is.False);
            IDisposable lifetime = (IDisposable)_storage;
            lifetime.Dispose();
            lifetime.Dispose();
            await Expect<ObjectDisposedException>(() => Invoke(operation, default));
            Assert.That(File.ReadAllBytes(FilePath("profile") + ".backup"), Is.EqualTo(new byte[] { 9 }));
        }

        [Test]
        public async Task Dispose_WhenCalledConcurrently_HasOneLifetimeOwner()
        {
            const int Iterations = 256;
            for (int index = 0; index < Iterations; index++)
            {
                if (index > 0)
                {
                    _application.Dispose();
                    Open();
                }
                IDisposable storage = (IDisposable)_storage;
                using (Barrier start = new Barrier(2))
                {
                    Action dispose = () =>
                    {
                        if (!start.SignalAndWait(TimeSpan.FromSeconds(5)))
                        {
                            throw new TimeoutException("Concurrent disposal workers did not rendezvous.");
                        }
                        storage.Dispose();
                    };
                    await Task.WhenAll(Task.Run(dispose), Task.Run(dispose));
                }
                storage.Dispose();
                await Expect<ObjectDisposedException>(() => _inspection.ListKeysAsync());
            }
            Assert.That(Directory.Exists(_directory), Is.False);
        }

        [TestCase(0, false)]
        [TestCase(1, false)]
        [TestCase(2, false)]
        [TestCase(3, false)]
        [TestCase(4, false)]
        [TestCase(5, false)]
        [TestCase(6, false)]
        [TestCase(0, true)]
        [TestCase(1, true)]
        [TestCase(2, true)]
        [TestCase(3, true)]
        [TestCase(4, true)]
        [TestCase(5, true)]
        [TestCase(6, true)]
        public async Task Operations_WhenQueued_CancelWithoutMutation(int operation, bool shutdown)
        {
            Seed("profile", string.Empty, 9);
            // Control only scheduling; the operation still enters through the public storage API.
            FieldInfo field = _storage.GetType().GetField("_gate", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            SemaphoreSlim gate = (SemaphoreSlim)field.GetValue(_storage);
            Task pending = null;
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                await gate.WaitAsync();
                try
                {
                    pending = Invoke(operation, cancellation.Token);
                    Assert.That(pending.IsCompleted, Is.False);
                    if (shutdown)
                    {
                        ((IDisposable)_storage).Dispose();
                    }
                    else
                    {
                        cancellation.Cancel();
                    }
                    await Expect<OperationCanceledException>(() => pending);
                }
                finally
                {
                    cancellation.Cancel();
                    gate.Release();
                    if (pending != null)
                    {
                        try { await pending; }
                        catch (OperationCanceledException) { }
                    }
                }
            }
            Assert.That(gate.CurrentCount, Is.EqualTo(1));
            Assert.That(File.ReadAllBytes(FilePath("profile")), Is.EqualTo(new byte[] { 9 }));
            Assert.That(Directory.GetFiles(_directory), Has.Length.EqualTo(1));
            if (shutdown)
            {
                await Expect<ObjectDisposedException>(() => _storage.WriteAsync("profile", new byte[] { 2 }));
                _application.Dispose();
                Open();
            }
            await _storage.WriteAsync("profile", new byte[] { 3 });
            Assert.That(await _storage.ReadAsync("profile"), Is.EqualTo(new byte[] { 3 }));
        }

        [TestCase(".tmp")]
        [TestCase(".backup")]
        public async Task Write_WhenFilePathIsObstructed_PreservesPreviousDataAndCanRetry(string suffix)
        {
            await _storage.WriteAsync("profile", new byte[] { 7, 8 });
            string obstacle = FilePath("profile") + suffix;
            Directory.CreateDirectory(obstacle);
            bool failed = false;
            try
            {
                try
                {
                    await _storage.WriteAsync("profile", new byte[] { 1, 2, 3 });
                }
                catch (IOException) { failed = true; }
                catch (UnauthorizedAccessException) { failed = true; }
                Assert.That(failed, Is.True);
                Assert.That(File.ReadAllBytes(FilePath("profile")), Is.EqualTo(new byte[] { 7, 8 }));
                Assert.That(Directory.GetFiles(_directory), Is.EqualTo(new[] { FilePath("profile") }));
            }
            finally
            {
                Directory.Delete(obstacle);
            }
            await _storage.WriteAsync("profile", new byte[] { 4, 5 });
            _application.Dispose();
            Open();
            Assert.That(await _storage.ReadAsync("profile"), Is.EqualTo(new byte[] { 4, 5 }));
        }

        private void Open()
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(new SaveModule());
            builder.Modules.Add(new UnitySaveModule(_config));
            _application = builder.Build();
            _storage = _application.Services.GetRequiredService<ISaveStorage>();
            _inspection = _application.Services.GetRequiredService<ISaveInspection>();
        }

        private string FilePath(string key) => Path.Combine(_directory, key + SaveConfig.FileExtension);

        private void Seed(string key, string suffix, byte value)
        {
            Directory.CreateDirectory(_directory);
            File.WriteAllBytes(FilePath(key) + suffix, new[] { value });
        }

        private Task Invoke(int operation, CancellationToken token)
        {
            switch (operation)
            {
                case 0: return _inspection.ListKeysAsync(token);
                case 1: return _storage.ReadAsync("profile", token);
                case 2: return _storage.TryReadAsync("profile", token);
                case 3: return _storage.ExistsAsync("profile", token);
                case 4: return _storage.WriteAsync("profile", new byte[] { 1 }, token);
                case 5: return _storage.DeleteAsync("profile", token);
                default: return _storage.DeleteAllAsync(token);
            }
        }

        private static async Task Expect<TException>(Func<Task> action) where TException : Exception
        {
            bool observed = false;
            try { await action(); }
            catch (TException) { observed = true; }
            Assert.That(observed, Is.True, typeof(TException).Name);
        }
    }
}
