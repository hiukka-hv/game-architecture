using System;
using System.IO;
using System.Text;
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
    public sealed class SaveServiceContractTests
    {
        private SaveConfig _config;
        private string _directory;
        private IApplication _application;
        private ISaveService _save;
        private ISaveSerializer _serializer;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<SaveConfig>();
            SetDirectory("save-service-test-" + Guid.NewGuid().ToString("N"));
            _directory = _config.ResolveDirectoryPath();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(new SaveModule());
            builder.Modules.Add(new UnitySaveModule(_config));
            _application = builder.Build();
            _save = _application.Services.GetRequiredService<ISaveService>();
            _serializer = _application.Services.GetRequiredService<ISaveSerializer>();
        }

        [TearDown]
        public void TearDown()
        {
            _application?.Dispose();
            if (_directory != null && Directory.Exists(_directory)) { Directory.Delete(_directory, true); }
            UnityEngine.Object.DestroyImmediate(_config);
        }

        [Test]
        public async Task Service_WhenSavingAndDeleting_PreservesValuesAndScopesCleanup()
        {
            PlayerData expected = Data();
            Assert.That(await _save.ExistsAsync("profile"), Is.False);
            await _save.SaveAsync("profile", expected);
            Assert.That(await _save.ExistsAsync("profile"), Is.True);
            AssertData(await _save.LoadAsync<PlayerData>("profile"));
            SaveLoadResult<PlayerData> loaded = await _save.TryLoadAsync<PlayerData>("profile");
            Assert.That(loaded.Success, Is.True);
            Assert.That(loaded.Status, Is.EqualTo(SaveLoadStatus.Succeeded));
            Assert.That(loaded.Error, Is.Null);
            AssertData(loaded.Value);
            await _save.SaveAsync("other", expected);
            string unrelated = Path.Combine(_directory, "notes.txt");
            File.WriteAllText(unrelated, "keep");
            await _save.DeleteAsync("profile");
            Assert.That(await _save.ExistsAsync("profile"), Is.False);
            AssertData(await _save.LoadAsync<PlayerData>("other"));
            await _save.DeleteAllAsync();
            Assert.That(await _save.ExistsAsync("other"), Is.False);
            Assert.That(File.ReadAllText(unrelated), Is.EqualTo("keep"));
        }

        [Test]
        public async Task Service_WhenMissing_DistinguishesRequiredAndOptionalLoad()
        {
            await Expect<FileNotFoundException>(() => _save.LoadAsync<PlayerData>("missing"));
            SaveLoadResult<PlayerData> result = await _save.TryLoadAsync<PlayerData>("missing");
            Assert.That(result.Status, Is.EqualTo(SaveLoadStatus.NotFound));
            Assert.That(result.Success, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(Directory.Exists(_directory), Is.False);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("../profile")]
        [TestCase(" leading")]
        public async Task Service_WhenKeyInvalid_RejectsBeforeFilesystemMutation(string key)
        {
            await Expect<ArgumentException>(() => _save.SaveAsync(key, Data()));
            await Expect<ArgumentException>(() => _save.LoadAsync<PlayerData>(key));
            await Expect<ArgumentException>(() => _save.TryLoadAsync<PlayerData>(key));
            await Expect<ArgumentException>(() => _save.ExistsAsync(key));
            await Expect<ArgumentException>(() => _save.DeleteAsync(key));
            Assert.That(Directory.Exists(_directory), Is.False);
        }

        [Test]
        public async Task Save_WhenValueNull_PreservesExistingFile()
        {
            await _save.SaveAsync("profile", Data());
            string path = Path.Combine(_directory, "profile" + SaveConfig.FileExtension);
            byte[] original = File.ReadAllBytes(path);
            await Expect<ArgumentNullException>(() => _save.SaveAsync<PlayerData>("profile", null));
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(original));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public async Task Service_WhenCallerAlreadyCanceled_PreservesStoredData(int operation)
        {
            await _save.SaveAsync("profile", Data());
            string path = Path.Combine(_directory, "profile" + SaveConfig.FileExtension);
            byte[] original = File.ReadAllBytes(path);
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                cancellation.Cancel();
                await Expect<OperationCanceledException>(() => Invoke(operation, cancellation.Token));
            }
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(original));
        }

        [Test]
        public void Serializer_WhenDtoSupported_RoundTripsNestedFieldsAndUnicode()
        {
            AssertData(_serializer.Deserialize<PlayerData>(_serializer.Serialize(Data())));
            Assert.Throws<ArgumentNullException>(() => _serializer.Serialize<PlayerData>(null));
            Assert.Throws<ArgumentNullException>(() => _serializer.Deserialize<PlayerData>(null));
            Assert.Throws<ArgumentException>(() => _serializer.Deserialize<PlayerData>(Array.Empty<byte>()));
            Assert.Throws<InvalidOperationException>(() =>
                _serializer.Deserialize<PlayerData>(Encoding.UTF8.GetBytes("{ invalid-json ]")));
            Assert.That(Directory.Exists(_directory), Is.False);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("../escape")]
        [TestCase("a/b")]
        [TestCase("space name")]
        public void Configuration_WhenDirectoryInvalid_FailsBeforeServiceUse(string name)
        {
            SetDirectory(name);
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(_config.Validate);
            Assert.That(exception.Message, Is.Not.Empty);
            Assert.Throws<InvalidOperationException>(() =>
                new UnitySaveModule(_config).ConfigureServices(new ServiceCollection()));
            Assert.That(Directory.Exists(_directory), Is.False);
        }

        [Test]
        public void Composition_WhenRequiredInputMissing_HasActionableFailure()
        {
            Assert.Throws<ArgumentNullException>(() => new UnitySaveModule(null));
            Assert.Throws<ArgumentNullException>(() => new UnitySaveModule(_config).ConfigureServices(null));
            Assert.Throws<ArgumentNullException>(() => new SaveModule().ConfigureServices(null));
        }

        private Task Invoke(int operation, CancellationToken token)
        {
            switch (operation)
            {
                case 0: return _save.SaveAsync("profile", Data(), token);
                case 1: return _save.LoadAsync<PlayerData>("profile", token);
                case 2: return _save.TryLoadAsync<PlayerData>("profile", token);
                case 3: return _save.ExistsAsync("profile", token);
                case 4: return _save.DeleteAsync("profile", token);
                default: return _save.DeleteAllAsync(token);
            }
        }

        private void SetDirectory(string name)
        {
            SerializedObject serialized = new SerializedObject(_config);
            serialized.FindProperty("directoryName").stringValue = name;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static PlayerData Data() => new PlayerData
        {
            Name = "Player Ω", Scores = new[] { 3, 8 }, Settings = new Preferences { Music = true }
        };

        private static void AssertData(PlayerData value)
        {
            Assert.That(value.Name, Is.EqualTo("Player Ω"));
            Assert.That(value.Scores, Is.EqualTo(new[] { 3, 8 }));
            Assert.That(value.Settings.Music, Is.True);
        }

        private static async Task Expect<TException>(Func<Task> action) where TException : Exception
        {
            bool observed = false;
            try { await action(); }
            catch (TException) { observed = true; }
            Assert.That(observed, Is.True, typeof(TException).Name);
        }

        [Serializable]
        private sealed class PlayerData
        {
            public string Name;
            public int[] Scores;
            public Preferences Settings;
        }

        [Serializable]
        private sealed class Preferences { public bool Music; }
    }
}
