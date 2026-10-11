using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Events;
using UnityArchitect.Platforms.Unity.RemoteConfig.Editor;
using UnityArchitect.Systems.RemoteConfig;
using UnityArchitect.Systems.Save;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.RemoteConfig.Tests
{
    [TestFixture]
    public sealed class RemoteConfigConfigTests
    {
        private readonly List<UnityEngine.Object> _objects =
            new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int index = _objects.Count - 1; index >= 0; index--)
            {
                UnityEngine.Object.DestroyImmediate(_objects[index]);
            }
            _objects.Clear();
        }

        [Test]
        public void ScopedKeyOptions_CountDuplicatesBeforeTypeFilter()
        {
            RemoteConfigConfig config = Create<RemoteConfigConfig>();
            RemoteConfigConfig other = Create<RemoteConfigConfig>();
            AddEntry(config, "shared", RemoteConfigValueType.Boolean, null);
            AddEntry(other, "shared", RemoteConfigValueType.Boolean, null);
            AddEntry(other, "other", RemoteConfigValueType.Boolean, null);
            Assert.That(RemoteConfigKeyCache.GetFreshOptions(config, RemoteConfigValueType.Boolean)
                .GetMatchCount("shared"), Is.EqualTo(1));
            Assert.That(RemoteConfigKeyCache.GetFreshOptions(config, RemoteConfigValueType.Boolean)
                .GetMatchCount("other"), Is.Zero);
            AddEntry(config, "shared", RemoteConfigValueType.String, null);
            Assert.That(RemoteConfigKeyCache.GetFreshOptions(config, RemoteConfigValueType.Boolean)
                .GetMatchCount("shared"), Is.EqualTo(2));
        }

        [Test]
        public void KeySelection_CommitsWithUndoAndRejectsStaleConfigAndTarget()
        {
            RemoteConfigConfig config = Create<RemoteConfigConfig>();
            RemoteConfigConfig target = Create<RemoteConfigConfig>();
            AddEntry(config, "selected", RemoteConfigValueType.Boolean, null);
            EditorUiSelectionSnapshot source = new EditorUiSelectionSnapshot(config);
            EditorUiSelectionSnapshot destination = new EditorUiSelectionSnapshot(target);
            string old = target.CacheKey;
            Assert.That(RemoteConfigKeyDrawer.ApplySelection(new UnityEngine.Object[] { target }, "cacheKey",
                "selected", config, RemoteConfigValueType.Boolean, destination, source), Is.True);
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            Assert.That(target.CacheKey, Is.EqualTo(old));
            AddEntry(config, "selected", RemoteConfigValueType.String, null);
            Assert.That(RemoteConfigKeyDrawer.ApplySelection(new UnityEngine.Object[] { target }, "cacheKey",
                "selected", config, RemoteConfigValueType.Boolean, destination, source), Is.False);
            Assert.That(RemoteConfigKeyDrawer.ApplySelection(new UnityEngine.Object[] { target }, "cacheKey",
                "selected", config, RemoteConfigValueType.Boolean, new EditorUiSelectionSnapshot(target),
                new EditorUiSelectionSnapshot(config)), Is.False);
            Assert.That(target.CacheKey, Is.EqualTo(old));
            Undo.ClearUndo(target);
        }

        [Test]
        public async Task DefaultsAndRemoteValuesUpdateOutputVariable()
        {
            RemoteConfigConfig config = Create<RemoteConfigConfig>();
            BoolVariable output = Create<BoolVariable>();
            AddEntry(
                config,
                "holiday_enabled",
                RemoteConfigValueType.Boolean,
                output,
                booleanValue: true);

            config.Validate();
            config.ApplyDefaultsToOutputs();
            Assert.That(output.Value, Is.True);

            IRemoteConfigSnapshotApplier applier =
                config.CreateSnapshotApplier(new ImmediateDispatcher());
            var snapshot = new RemoteConfigSnapshot(
                new Dictionary<string, RemoteConfigValue>
                {
                    ["holiday_enabled"] =
                        RemoteConfigValue.FromBoolean(false)
                },
                RemoteConfigOrigin.Remote,
                DateTimeOffset.UtcNow);

            await applier.ApplyAsync(snapshot);

            Assert.That(output.Value, Is.False);
        }

        [Test]
        public void OutputVariableTypeMustMatchEntryType()
        {
            RemoteConfigConfig config = Create<RemoteConfigConfig>();
            IntVariable output = Create<IntVariable>();
            AddEntry(
                config,
                "holiday_enabled",
                RemoteConfigValueType.Boolean,
                output,
                booleanValue: true);

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(config.Validate);

            StringAssert.Contains("BoolVariable", exception.Message);
        }

        [Test]
        public void DuplicateKeysAreRejectedAfterNormalization()
        {
            RemoteConfigConfig config = Create<RemoteConfigConfig>();
            AddEntry(
                config,
                "difficulty",
                RemoteConfigValueType.Integer,
                null,
                integerValue: 1);
            AddEntry(
                config,
                " difficulty ",
                RemoteConfigValueType.Integer,
                null,
                integerValue: 2);

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(config.Validate);

            StringAssert.Contains("more than once", exception.Message);
        }

        [Test]
        public void IntVariableRejectsValuesOutsideItsRuntimeRange()
        {
            RemoteConfigConfig config = Create<RemoteConfigConfig>();
            AddEntry(
                config,
                "coins",
                RemoteConfigValueType.Integer,
                Create<IntVariable>(),
                integerValue: (long)int.MaxValue + 1L);

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(config.Validate);

            StringAssert.Contains("IntVariable", exception.Message);
        }

        [Test]
        public void KeyDrawerReadsReuseDiscoverySnapshot()
        {
            RemoteConfigKeyCache.RefreshForTests();
            int discoveryCount = RemoteConfigKeyCache.DiscoveryCount;

            for (int index = 0; index < 20; index++)
            {
                RemoteConfigKeyCache.GetOptions(
                    RemoteConfigValueType.Boolean,
                    string.Empty,
                    out _,
                    out _,
                    out _);
            }

            Assert.That(
                RemoteConfigKeyCache.DiscoveryCount,
                Is.EqualTo(discoveryCount));

            RemoteConfigKeyCache.Invalidate();
            RemoteConfigKeyCache.RefreshForTests();
            Assert.That(
                RemoteConfigKeyCache.DiscoveryCount,
                Is.EqualTo(discoveryCount + 1));
        }

        [Test]
        public void KeyDrawerMissingValuesReuseBoundedBaseOptions()
        {
            RemoteConfigKeyCache.RefreshForTests();
            RemoteConfigKeyCache.GetOptions(
                null,
                "missing_a",
                out string[] labels,
                out string[] keys,
                out int selectedIndex);

            Assert.That(selectedIndex, Is.EqualTo(-1));
            for (int index = 0; index < keys.Length; index++)
            {
                Assert.That(labels[index], Is.EqualTo(
                    string.IsNullOrEmpty(keys[index]) ? "None" : keys[index]));
            }

            for (int index = 0; index < 20; index++)
            {
                RemoteConfigKeyCache.GetOptions(
                    null,
                    "missing_" + index,
                    out string[] nextLabels,
                    out string[] nextKeys,
                    out int nextSelectedIndex);
                Assert.That(nextLabels, Is.SameAs(labels));
                Assert.That(nextKeys, Is.SameAs(keys));
                Assert.That(nextSelectedIndex, Is.EqualTo(-1));
            }
        }

        [Test]
        public void KeyOptionSet_PreservesDuplicateMatchCount()
        {
            var options = new RemoteConfigKeyCache.OptionSet(
                new[] { "None", "difficulty", "difficulty" },
                new[] { string.Empty, "difficulty", "difficulty" },
                new[]
                {
                    RemoteConfigValueType.String,
                    RemoteConfigValueType.Integer,
                    RemoteConfigValueType.Number
                },
                new[] { string.Empty, "Integer", "Number" },
                new[]
                {
                    "Clear",
                    "difficulty · Integer · ambiguous",
                    "difficulty · Number · ambiguous"
                },
                new[] { 1, 2, 2 });

            Assert.That(options.GetIndex("difficulty"), Is.EqualTo(1));
            Assert.That(options.GetMatchCount("difficulty"), Is.EqualTo(2));
        }

        [Test]
        public void DisabledCacheDoesNotRequireAKeyOrSaveDependency()
        {
            RemoteConfigConfig config = Create<RemoteConfigConfig>();
            var serialized = new SerializedObject(config);
            serialized.FindProperty("isCacheDisabled").boolValue = true;
            serialized.FindProperty("cacheKey").stringValue = string.Empty;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.DoesNotThrow(config.Validate);
            Assert.That(config.IsCacheEnabled, Is.False);

            var module = new UnityRemoteConfigModule(config);
            CollectionAssert.DoesNotContain(
                module.Dependencies,
                typeof(SaveModule));
        }

        [Test]
        public async Task JsonDefaultAndRemoteValueUpdateStringVariable()
        {
            RemoteConfigConfig config = Create<RemoteConfigConfig>();
            StringVariable output = Create<StringVariable>();
            AddEntry(
                config,
                "ui_layout",
                RemoteConfigValueType.Json,
                output,
                jsonValue: "{ \"columns\": 2 }");

            config.Validate();
            config.ApplyDefaultsToOutputs();
            Assert.That(output.Value, Is.EqualTo("{\"columns\":2}"));

            IRemoteConfigSnapshotApplier applier =
                config.CreateSnapshotApplier(new ImmediateDispatcher());
            var snapshot = new RemoteConfigSnapshot(
                new Dictionary<string, RemoteConfigValue>
                {
                    ["ui_layout"] = RemoteConfigValue.FromJson(
                        "{ \"columns\": 3 }")
                },
                RemoteConfigOrigin.Remote,
                DateTimeOffset.UtcNow);

            await applier.ApplyAsync(snapshot);

            Assert.That(output.Value, Is.EqualTo("{\"columns\":3}"));
        }

        [Test]
        public void DisabledOutputPreservesVariableWithoutWriting()
        {
            RemoteConfigConfig config = Create<RemoteConfigConfig>();
            BoolVariable output = Create<BoolVariable>();
            output.SetValue(false);
            AddEntry(
                config,
                "holiday_enabled",
                RemoteConfigValueType.Boolean,
                output,
                booleanValue: true,
                writeToVariable: false);

            config.Validate();
            config.ApplyDefaultsToOutputs();

            Assert.That(config.Entries[0].OutputVariable, Is.SameAs(output));
            Assert.That(config.Entries[0].WritesToVariable, Is.False);
            Assert.That(output.Value, Is.False);
        }

        [Test]
        public async Task PlatformProviderKeyMapsBackToLogicalKey()
        {
            RemoteConfigConfig config = Create<RemoteConfigConfig>();
            AddEntry(
                config,
                "mission_duration",
                RemoteConfigValueType.Number,
                null,
                numberValue: 45d,
                androidKeyOverride: "android_mission_duration");
            IReadOnlyDictionary<string, RemoteConfigValue> defaults =
                config.CreateDefaults();
            var keyMap = new RemoteConfigProviderKeyMap(
                config.Entries,
                defaults,
                RemoteConfigProviderKeyMap.Platform.Android);

            Assert.That(
                keyMap.ProviderDefaults.ContainsKey(
                    "android_mission_duration"),
                Is.True);

            IRemoteConfigSource source = keyMap.Wrap(
                new TestSource(
                    new Dictionary<string, RemoteConfigValue>
                    {
                        ["android_mission_duration"] =
                            RemoteConfigValue.FromNumber(30d)
                    }));
            RemoteConfigPayload payload = await source.FetchAsync();

            Assert.That(
                payload.Values["mission_duration"].GetNumber(),
                Is.EqualTo(30d));
            Assert.That(
                payload.Values.ContainsKey("android_mission_duration"),
                Is.False);
        }

        [Test]
        public void DuplicateResolvedPlatformKeysAreRejected()
        {
            RemoteConfigConfig config = Create<RemoteConfigConfig>();
            AddEntry(
                config,
                "first",
                RemoteConfigValueType.Boolean,
                null,
                androidKeyOverride: "shared_android_key");
            AddEntry(
                config,
                "second",
                RemoteConfigValueType.Boolean,
                null,
                androidKeyOverride: "shared_android_key");

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(config.Validate);

            StringAssert.Contains("Android", exception.Message);
            StringAssert.Contains("shared_android_key", exception.Message);
        }

        [Test]
        public void LegacyAssignedOutputMigratesToEnabledWriting()
        {
            RemoteConfigConfig config = Create<RemoteConfigConfig>();
            BoolVariable output = Create<BoolVariable>();
            AddEntry(
                config,
                "legacy_enabled",
                RemoteConfigValueType.Boolean,
                output,
                writeToVariable: false,
                serializationVersion: 0);

            RemoteConfigEntry entry = config.Entries[0];
            entry.OnAfterDeserialize();

            Assert.That(entry.WritesToVariable, Is.True);
        }

        private T Create<T>() where T : ScriptableObject
        {
            T value = ScriptableObject.CreateInstance<T>();
            _objects.Add(value);
            return value;
        }

        private static void AddEntry(
            RemoteConfigConfig config,
            string key,
            RemoteConfigValueType type,
            ScriptableVariableBase output,
            string stringValue = "",
            bool booleanValue = false,
            long integerValue = 0L,
            double numberValue = 0d,
            string jsonValue = "{}",
            string androidKeyOverride = "",
            string iosKeyOverride = "",
            bool? writeToVariable = null,
            int serializationVersion = 1)
        {
            var serialized = new SerializedObject(config);
            SerializedProperty entries =
                serialized.FindProperty("entries");
            int index = entries.arraySize;
            entries.InsertArrayElementAtIndex(index);
            SerializedProperty entry =
                entries.GetArrayElementAtIndex(index);
            entry.FindPropertyRelative("key").stringValue = key;
            entry.FindPropertyRelative("androidKeyOverride").stringValue =
                androidKeyOverride;
            entry.FindPropertyRelative("iosKeyOverride").stringValue =
                iosKeyOverride;
            entry.FindPropertyRelative("type").enumValueIndex = (int)type;
            entry.FindPropertyRelative("stringValue").stringValue =
                stringValue;
            entry.FindPropertyRelative("booleanValue").boolValue =
                booleanValue;
            entry.FindPropertyRelative("integerValue").longValue =
                integerValue;
            entry.FindPropertyRelative("numberValue").doubleValue =
                numberValue;
            entry.FindPropertyRelative("jsonValue").stringValue = jsonValue;
            entry.FindPropertyRelative("description").stringValue =
                string.Empty;
            entry.FindPropertyRelative("outputVariable")
                .objectReferenceValue = output;
            entry.FindPropertyRelative("writeToVariable").boolValue =
                writeToVariable ?? output != null;
            entry.FindPropertyRelative("serializationVersion").intValue =
                serializationVersion;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private sealed class TestSource : IRemoteConfigSource
        {
            private readonly IReadOnlyDictionary<string, RemoteConfigValue>
                _values;

            public TestSource(
                IReadOnlyDictionary<string, RemoteConfigValue> values)
            {
                _values = values;
            }

            public Task<RemoteConfigPayload> FetchAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(
                    new RemoteConfigPayload(
                        _values,
                        DateTimeOffset.UtcNow));
            }
        }
    }

    internal sealed class ImmediateDispatcher : IMainThreadDispatcher
    {
        public bool IsMainThread => true;

        public bool TryPost(Action action)
        {
            action();
            return true;
        }

        public void Post(Action action)
        {
            action();
        }

        public Task InvokeAsync(
            Action action,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            action();
            return Task.CompletedTask;
        }

        public Task<TResult> InvokeAsync<TResult>(
            Func<TResult> function,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(function());
        }
    }
}
