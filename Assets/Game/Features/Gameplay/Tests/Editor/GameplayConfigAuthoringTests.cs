using System.Reflection;
using Game.Gameplay;
using Game.Mission;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Advertising;
using UnityArchitect.Platforms.Unity.Input;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Systems.Advertising;

namespace Game.Tests.Gameplay
{
    public sealed class GameplayConfigAuthoringTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

        [Test]
        public void GameplayConfig_WhenInspected_UsesFieldOwnedSelectors()
        {
            ResourceAddressAttribute levelAttribute = typeof(GameplayConfig).GetField("levelAddress", Flags)
                .GetCustomAttribute<ResourceAddressAttribute>();
            Assert.That(levelAttribute, Is.Not.Null);
            Assert.That(levelAttribute.AssetType, Is.EqualTo(typeof(GameObject)));
            Assert.That(levelAttribute.AddressPrefix, Is.EqualTo("gameplay/levels/"));
            Assert.That(typeof(GameplayConfig).GetField("gameplayInputMapId", Flags)
                .GetCustomAttribute<InputMapIdAttribute>(), Is.Not.Null);
            Assert.That(typeof(GameplayConfig).GetField("returnToMenuActionId", Flags)
                .GetCustomAttribute<InputActionIdAttribute>().MapPropertyName, Is.EqualTo("gameplayInputMapId"));
        }

        [Test]
        public void MissionModeConfig_WhenInspected_UsesFieldOwnedSelectors()
        {
            ResourceAddressAttribute playerAttribute = typeof(MissionModeConfig).GetField("playerAddress", Flags)
                .GetCustomAttribute<ResourceAddressAttribute>();
            Assert.That(playerAttribute, Is.Not.Null);
            Assert.That(playerAttribute.AssetType, Is.EqualTo(typeof(GameObject)));
            Assert.That(playerAttribute.AddressPrefix, Is.EqualTo("gameplay/players/"));
            Assert.That(typeof(MissionModeConfig).GetField("inputMapId", Flags)
                .GetCustomAttribute<InputMapIdAttribute>(), Is.Not.Null);
            Assert.That(typeof(MissionModeConfig).GetField("moveActionId", Flags)
                .GetCustomAttribute<InputActionIdAttribute>().MapPropertyName, Is.EqualTo("inputMapId"));
            AdvertisingPlacementIdAttribute rewarded = typeof(MissionModeConfig)
                .GetField("rewardedAdPlacementId", Flags).GetCustomAttribute<AdvertisingPlacementIdAttribute>();
            Assert.That(rewarded, Is.Not.Null);
            Assert.That(rewarded.HasBehaviorFilter, Is.True);
            Assert.That(rewarded.Behavior, Is.EqualTo(AdvertisingBehavior.Rewarded));
        }

        [Test]
        public void GameplayConfig_WhenSelected_DoesNotUseCustomInspector()
        {
            GameplayConfig config =
                ScriptableObject.CreateInstance<GameplayConfig>();
            UnityEditor.Editor editor = null;

            try
            {
                editor = UnityEditor.Editor.CreateEditor(config);

                Assert.That(editor, Is.Not.Null);
                Assert.That(
                    editor.GetType().Name,
                    Is.Not.EqualTo("GameplayConfigEditor"));
            }
            finally
            {
                Object.DestroyImmediate(editor);
                Object.DestroyImmediate(config);
            }
        }
    }
}
