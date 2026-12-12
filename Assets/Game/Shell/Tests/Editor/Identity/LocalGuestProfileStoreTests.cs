using System;
using System.IO;
using System.Threading.Tasks;
using Game.Configuration;
using Game.Persistent;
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
    public sealed class LocalGuestProfileStoreTests
    {
        private IApplication _application;
        private SaveConfig _config;
        private string _directory;
        private IVersionedSaveService _save;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<SaveConfig>();
            SerializedObject serialized = new SerializedObject(_config);
            serialized.FindProperty("directoryName").stringValue =
                "LocalGuestProfileTests_" + Guid.NewGuid().ToString("N");
            serialized.ApplyModifiedPropertiesWithoutUndo();
            _directory = _config.ResolveDirectoryPath();

            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(new SaveModule());
            builder.Modules.Add(new UnitySaveModule(_config));
            _application = builder.Build();
            _save = _application.Services.GetRequiredService<IVersionedSaveService>();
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
                Assert.That(Path.GetFileName(_directory), Does.StartWith("LocalGuestProfileTests_"));
                Directory.Delete(_directory, true);
            }
        }

        [Test]
        public async Task OpenAsync_WhenIdentityIsMissing_PersistsOneSubjectAcrossStoreInstances()
        {
            LocalGuestProfileStore firstStore = new LocalGuestProfileStore(_save);
            PlayerProgressProfile first = await firstStore.OpenAsync(GameRuntimeMode.Sandbox);
            PlayerProgressProfile repeated = await firstStore.OpenAsync(GameRuntimeMode.Sandbox);
            PlayerProgressProfile reopened = await new LocalGuestProfileStore(_save)
                .OpenAsync(GameRuntimeMode.Sandbox);
            PlayerProgressProfile production = await new LocalGuestProfileStore(_save)
                .OpenAsync(GameRuntimeMode.Production);

            Assert.That(first.Kind, Is.EqualTo(PlayerProgressProfileKind.Guest));
            Assert.That(first.SubjectId, Is.EqualTo(reopened.SubjectId));
            Assert.That(first.SubjectId, Is.EqualTo(production.SubjectId));
            Assert.That(first.StorageKey, Is.Not.EqualTo(production.StorageKey));
            Assert.That(repeated, Is.SameAs(first));
            Assert.That(firstStore.ActiveProfile, Is.SameAs(first));
        }

        [Test]
        public async Task OpenAsync_WhenStoredIdentityIsInvalid_DoesNotReplaceIt()
        {
            await _save.SaveAsync(
                LocalGuestProfileStore.SaveKey,
                new TestIdentityDocument { SubjectId = "not-a-guid" },
                1);
            LocalGuestProfileStore store = new LocalGuestProfileStore(_save);

            try
            {
                await store.OpenAsync(GameRuntimeMode.Sandbox);
                Assert.Fail("Invalid stored identity must be rejected.");
            }
            catch (InvalidOperationException exception)
            {
                Assert.That(exception.Message, Does.Contain("Stored guest identity is invalid"));
            }
            Assert.That(store.ActiveProfile, Is.Null);
            VersionedSaveLoadResult<TestIdentityDocument> stored = await _save
                .TryLoadAsync<TestIdentityDocument>(LocalGuestProfileStore.SaveKey, 1);
            Assert.That(stored.Value.SubjectId, Is.EqualTo("not-a-guid"));
        }

        [Test]
        public async Task OpenAsync_WhenIdentitySchemaIsNewer_DoesNotCreateAnotherSubject()
        {
            await _save.SaveAsync(
                LocalGuestProfileStore.SaveKey,
                new TestIdentityDocument { SubjectId = Guid.NewGuid().ToString("N") },
                2);
            LocalGuestProfileStore store = new LocalGuestProfileStore(_save);

            try
            {
                await store.OpenAsync(GameRuntimeMode.Sandbox);
                Assert.Fail("A newer identity schema must be rejected.");
            }
            catch (InvalidOperationException exception)
            {
                Assert.That(exception.Message, Does.Contain("NewerSchema"));
            }
            Assert.That(store.ActiveProfile, Is.Null);
            VersionedSaveLoadResult<TestIdentityDocument> stored = await _save
                .TryLoadAsync<TestIdentityDocument>(LocalGuestProfileStore.SaveKey, 2);
            Assert.That(stored.Success, Is.True);
        }

        [Test]
        public async Task OpenAsync_WhenEnvironmentChangesWhileActive_RejectsTheChange()
        {
            LocalGuestProfileStore store = new LocalGuestProfileStore(_save);
            PlayerProgressProfile original = await store.OpenAsync(GameRuntimeMode.Sandbox);

            try
            {
                await store.OpenAsync(GameRuntimeMode.Production);
                Assert.Fail("Changing the active environment must be rejected.");
            }
            catch (InvalidOperationException exception)
            {
                Assert.That(exception.Message, Does.Contain("cannot change environment"));
            }
            Assert.That(store.ActiveProfile, Is.SameAs(original));
        }

        [Serializable]
        private sealed class TestIdentityDocument
        {
            public string SubjectId;
        }
    }
}
