using System;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Save;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;

namespace Game.Identity.Tests
{
    public sealed class UnityPlayerProgressSerializationTests
    {
        private IApplication _application;
        private SaveConfig _config;
        private string _directory;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<SaveConfig>();
            SerializedObject serialized = new SerializedObject(_config);
            serialized.FindProperty("directoryName").stringValue =
                "PlayerProgressSerializationTests_" + Guid.NewGuid().ToString("N");
            serialized.ApplyModifiedPropertiesWithoutUndo();
            _directory = _config.ResolveDirectoryPath();

            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(new SaveModule());
            builder.Modules.Add(new UnitySaveModule(_config));
            _application = builder.Build();
        }

        [TearDown]
        public void TearDown()
        {
            _application?.Dispose();
            if (_config != null)
            {
                UnityEngine.Object.DestroyImmediate(_config);
            }
            if (Directory.Exists(_directory))
            {
                Assert.That(Path.GetFileName(_directory), Does.StartWith("PlayerProgressSerializationTests_"));
                Directory.Delete(_directory, true);
            }
        }

        [Test]
        public async Task Session_WhenSavedWithUnitySerializer_ReopensTheJournalAndFeatureData()
        {
            ISaveSerializer serializer = _application.Services.GetRequiredService<ISaveSerializer>();
            IVersionedSaveService save = _application.Services.GetRequiredService<IVersionedSaveService>();
            PlayerProgressDataDefinition<TestProgressData> definition =
                new PlayerProgressDataDefinition<TestProgressData>(
                    "test.progress", 1,
                    () => new TestProgressData { Coins = 0, Levels = Array.Empty<int>() },
                    data => data.Coins < 0 || data.Levels == null ? "Invalid progress." : null);
            PlayerProgressRegistry registry = new PlayerProgressRegistry(
                serializer, 8192, snapshot => null);
            registry.Register(definition);
            PlayerProgressProfile profile = new PlayerProgressProfile(
                "sandbox", "local", Guid.NewGuid().ToString("N"),
                PlayerProgressProfileKind.Guest);

            PlayerProgressSession initial = new PlayerProgressSession(registry, save, profile);
            Assert.That((await initial.OpenAsync(true)).Success, Is.True);
            PlayerProgressDraft draft = initial.BeginEdit();
            draft.Set(definition, new TestProgressData { Coins = 75, Levels = new[] { 2, 4 } });
            Assert.That((await initial.CommitAsync(draft, true)).Success, Is.True);
            await initial.CloseAsync();

            PlayerProgressSession reopened = new PlayerProgressSession(registry, save, profile);
            Assert.That((await reopened.OpenAsync()).Success, Is.True);
            TestProgressData loaded = reopened.Read(definition);
            Assert.That(loaded.Coins, Is.EqualTo(75));
            Assert.That(loaded.Levels, Is.EqualTo(new[] { 2, 4 }));
            Assert.That(reopened.IsDirty, Is.False);
            await reopened.CloseAsync();
        }

        [Serializable]
        private sealed class TestProgressData
        {
            public int Coins;
            public int[] Levels;
        }
    }
}
