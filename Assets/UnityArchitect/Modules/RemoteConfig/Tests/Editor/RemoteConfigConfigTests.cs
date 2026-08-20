using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Events;
using UnityArchitect.Platforms.Unity.RemoteConfig.Editor;
using UnityArchitect.Systems.RemoteConfig;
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
            double numberValue = 0d)
        {
            var serialized = new SerializedObject(config);
            SerializedProperty entries =
                serialized.FindProperty("entries");
            int index = entries.arraySize;
            entries.InsertArrayElementAtIndex(index);
            SerializedProperty entry =
                entries.GetArrayElementAtIndex(index);
            entry.FindPropertyRelative("key").stringValue = key;
            entry.FindPropertyRelative("type").enumValueIndex = (int)type;
            entry.FindPropertyRelative("stringValue").stringValue =
                stringValue;
            entry.FindPropertyRelative("booleanValue").boolValue =
                booleanValue;
            entry.FindPropertyRelative("integerValue").longValue =
                integerValue;
            entry.FindPropertyRelative("numberValue").doubleValue =
                numberValue;
            entry.FindPropertyRelative("description").stringValue =
                string.Empty;
            entry.FindPropertyRelative("outputVariable")
                .objectReferenceValue = output;
            serialized.ApplyModifiedPropertiesWithoutUndo();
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
