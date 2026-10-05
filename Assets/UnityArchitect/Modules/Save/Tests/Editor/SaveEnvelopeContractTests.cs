using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Platforms.Unity.Save.Tests
{
    public sealed class SaveEnvelopeContractTests
    {
        private SaveConfig _config;
        private string _directory;
        private IApplication _application;
        private IVersionedSaveService _save;
        private ISaveStorage _storage;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<SaveConfig>();
            SerializedObject serialized = new SerializedObject(_config);
            serialized.FindProperty("directoryName").stringValue = "save-envelope-test-" + Guid.NewGuid().ToString("N");
            serialized.ApplyModifiedPropertiesWithoutUndo();
            _directory = _config.ResolveDirectoryPath();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(new SaveModule());
            builder.Modules.Add(new UnitySaveModule(_config));
            _application = builder.Build();
            _save = _application.Services.GetRequiredService<IVersionedSaveService>();
            _storage = _application.Services.GetRequiredService<ISaveStorage>();
        }

        [TearDown]
        public void TearDown()
        {
            _application?.Dispose();
            if (_directory != null && Directory.Exists(_directory)) { Directory.Delete(_directory, true); }
            UnityEngine.Object.DestroyImmediate(_config);
        }

        [Test]
        public async Task Save_WhenCurrentFormat_RoundTripsWithPayloadChecksum()
        {
            await _save.SaveAsync("profile", new Value { Count = 42 }, 3);
            byte[] original = await _storage.ReadAsync("profile");
            Envelope envelope = JsonUtility.FromJson<Envelope>(Encoding.UTF8.GetString(original));
            Assert.That(envelope.FormatVersion, Is.EqualTo(SaveEnvelopeFormat.Current));
            Assert.That(envelope.SchemaVersion, Is.EqualTo(3));
            byte[] payload = Convert.FromBase64String(envelope.Payload);
            using (SHA256 hash = SHA256.Create())
            {
                Assert.That(envelope.PayloadChecksum, Is.EqualTo(Convert.ToBase64String(hash.ComputeHash(payload))));
            }
            VersionedSaveLoadResult<Value> loaded = await _save.TryLoadAsync<Value>("profile", 3);
            Assert.That(loaded.Success, Is.True);
            Assert.That(loaded.Value.Count, Is.EqualTo(42));
            Assert.That(loaded.StoredSchemaVersion, Is.EqualTo(3));
            Assert.That(loaded.TargetSchemaVersion, Is.EqualTo(3));
            Assert.That(loaded.WasMigrated, Is.False);
            Assert.That(loaded.Error, Is.Null);
            Assert.That(await _storage.ReadAsync("profile"), Is.EqualTo(original));
        }

        [TestCase("payload-changed")]
        [TestCase("checksum-missing")]
        [TestCase("checksum-wrong")]
        [TestCase("base64-invalid")]
        [TestCase("format-unsupported")]
        [TestCase("schema-negative")]
        [TestCase("payload-empty")]
        [TestCase("json-invalid")]
        public async Task Load_WhenEnvelopeCorrupt_ReportsErrorWithoutOverwriting(string fault)
        {
            await _save.SaveAsync("profile", new Value { Count = 42 }, 3);
            Envelope envelope = JsonUtility.FromJson<Envelope>(
                Encoding.UTF8.GetString(await _storage.ReadAsync("profile")));
            switch (fault)
            {
                case "payload-changed":
                    envelope.Payload = Convert.ToBase64String(Encoding.UTF8.GetBytes("{\"Count\":99}"));
                    break;
                case "checksum-missing": envelope.PayloadChecksum = null; break;
                case "checksum-wrong": envelope.PayloadChecksum = "incorrect"; break;
                case "base64-invalid": envelope.Payload = "not-base64!"; break;
                case "format-unsupported": envelope.FormatVersion = 99; break;
                case "schema-negative": envelope.SchemaVersion = -1; break;
                case "payload-empty": envelope.Payload = string.Empty; break;
            }
            byte[] damaged = Encoding.UTF8.GetBytes(fault == "json-invalid"
                ? "{ invalid-json ]" : JsonUtility.ToJson(envelope));
            await _storage.WriteAsync("profile", damaged);
            VersionedSaveLoadResult<Value> result = await _save.TryLoadAsync<Value>("profile", 3);
            Assert.That(result.Status, Is.EqualTo(VersionedSaveLoadStatus.Corrupted));
            Assert.That(result.Success, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error, Is.Not.Empty);
            Assert.That(await _storage.ReadAsync("profile"), Is.EqualTo(damaged));
            Assert.That(Directory.GetFiles(_directory), Has.Length.EqualTo(1));
        }

        [Test]
        public async Task Save_WhenInputInvalid_DoesNotReplacePriorEnvelope()
        {
            await _save.SaveAsync("profile", new Value { Count = 42 }, 3);
            byte[] original = await _storage.ReadAsync("profile");
            await Expect<ArgumentOutOfRangeException>(() => _save.SaveAsync("profile", new Value(), -1));
            await Expect<ArgumentNullException>(() => _save.SaveAsync<Value>("profile", null, 3));
            await Expect<ArgumentOutOfRangeException>(() => _save.TryLoadAsync<Value>("profile", -1));
            Assert.That(await _storage.ReadAsync("profile"), Is.EqualTo(original));
        }

        private static async Task Expect<TException>(Func<Task> action) where TException : Exception
        {
            bool observed = false;
            try { await action(); }
            catch (TException) { observed = true; }
            Assert.That(observed, Is.True, typeof(TException).Name);
        }

        [Serializable]
        private sealed class Value { public int Count; }

        [Serializable]
        private sealed class Envelope
        {
            public int FormatVersion;
            public int SchemaVersion;
            public string Payload;
            public string PayloadChecksum;
        }
    }
}
