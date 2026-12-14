using System;
using System.Collections.Generic;
using Game.Gameplay;
using Game.Mission;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests.Mission
{
    public sealed class MissionSessionTests
    {
        private const string MissionConfigPath =
            "Assets/Game/LevelBase/Gameplay/Examples/Mission/Configs/MissionConfig.asset";
        private const string SnapshotChannelPath =
            "Assets/Game/LevelBase/Gameplay/Examples/Mission/Configs/" +
            "MissionSnapshotEventChannel.asset";
        private const string EnergyOrbPath =
            "Assets/Game/LevelBase/Gameplay/Examples/Mission/Prefabs/World/" +
            "EnergyOrb.prefab";

        [Test]
        public void MissionAssets_WhenImported_AreValidAndComposable()
        {
            MissionConfig config =
                AssetDatabase.LoadAssetAtPath<MissionConfig>(MissionConfigPath);
            MissionSnapshotEventChannel channel =
                AssetDatabase.LoadAssetAtPath<MissionSnapshotEventChannel>(
                    SnapshotChannelPath);
            GameObject orb = AssetDatabase.LoadAssetAtPath<GameObject>(
                EnergyOrbPath);

            Assert.That(config, Is.Not.Null);
            Assert.DoesNotThrow(config.Validate);
            Assert.That(config.EnergyOrbAddress, Is.EqualTo("EnergyOrb"));
            Assert.That(channel, Is.Not.Null);
            Assert.That(orb, Is.Not.Null);
            Assert.DoesNotThrow(
                orb.GetComponent<EnergyOrbView>().ValidateConfiguration);
        }

        [Test]
        public void SnapshotChannel_WhenRaised_UsesPriorityAndDisposableOwnership()
        {
            MissionSnapshotEventChannel channel =
                ScriptableObject.CreateInstance<MissionSnapshotEventChannel>();
            List<string> calls = new List<string>();
            UnityArchitect.Platforms.Unity.Events.IScriptableSubscription first =
                channel.Subscribe(_ => calls.Add("first"), priority: 0);
            UnityArchitect.Platforms.Unity.Events.IScriptableSubscription high =
                channel.Subscribe(_ => calls.Add("high"), priority: 10);

            try
            {
                MissionSnapshot snapshot = new MissionSnapshot(
                    1,
                    3,
                    12f,
                    true,
                    false,
                    false);
                channel.Raise(snapshot);
                Assert.That(calls, Is.EqualTo(new[] { "high", "first" }));

                calls.Clear();
                high.Dispose();
                channel.Raise(snapshot);
                Assert.That(calls, Is.EqualTo(new[] { "first" }));
                Assert.That(channel.SubscriberCount, Is.EqualTo(1));
            }
            finally
            {
                first.Dispose();
                high.Dispose();
                UnityEngine.Object.DestroyImmediate(channel);
            }
        }

        [Test]
        public void Snapshot_WhenStateIsContradictory_IsRejected()
        {
            Assert.That(
                () => new MissionSnapshot(0, 1, 3f, true, true, false),
                Throws.ArgumentException);
            Assert.That(
                () => new MissionSnapshot(0, 1, 3f, false, false, true),
                Throws.ArgumentException);
        }
    }
}
