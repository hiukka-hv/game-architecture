using System.Reflection;
using Game.Gameplay;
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
        [Test]
        public void GameplayConfig_WhenInspected_UsesFieldOwnedSelectors()
        {
            const BindingFlags Flags =
                BindingFlags.Instance | BindingFlags.NonPublic;
            FieldInfo level = typeof(GameplayConfig).GetField(
                "levelAddress",
                Flags);
            FieldInfo player = typeof(GameplayConfig).GetField(
                "playerAddress",
                Flags);
            FieldInfo gameplayMap = typeof(GameplayConfig).GetField(
                "gameplayInputMapId",
                Flags);
            FieldInfo rewardedPlacement = typeof(GameplayConfig).GetField(
                "rewardedAdPlacementId",
                Flags);
            FieldInfo returnAction = typeof(GameplayConfig).GetField(
                "returnToMenuActionId",
                Flags);
            FieldInfo moveAction = typeof(GameplayConfig).GetField(
                "moveActionId",
                Flags);

            ResourceAddressAttribute levelAttribute =
                level.GetCustomAttribute<ResourceAddressAttribute>();
            Assert.That(levelAttribute, Is.Not.Null);
            Assert.That(levelAttribute.AssetType, Is.EqualTo(typeof(GameObject)));
            Assert.That(
                levelAttribute.AddressPrefix,
                Is.EqualTo("gameplay/levels/"));
            ResourceAddressAttribute playerAttribute =
                player.GetCustomAttribute<ResourceAddressAttribute>();
            Assert.That(playerAttribute, Is.Not.Null);
            Assert.That(playerAttribute.AssetType, Is.EqualTo(typeof(GameObject)));
            Assert.That(
                playerAttribute.AddressPrefix,
                Is.EqualTo("gameplay/players/"));
            Assert.That(
                gameplayMap.GetCustomAttribute<InputMapIdAttribute>(),
                Is.Not.Null);
            AdvertisingPlacementIdAttribute rewardedAttribute =
                rewardedPlacement.GetCustomAttribute<
                    AdvertisingPlacementIdAttribute>();
            Assert.That(rewardedAttribute, Is.Not.Null);
            Assert.That(rewardedAttribute.HasBehaviorFilter, Is.True);
            Assert.That(
                rewardedAttribute.Behavior,
                Is.EqualTo(AdvertisingBehavior.Rewarded));
            Assert.That(
                moveAction.GetCustomAttribute<InputActionIdAttribute>()
                    .MapPropertyName,
                Is.EqualTo("gameplayInputMapId"));
            Assert.That(
                returnAction.GetCustomAttribute<InputActionIdAttribute>()
                    .MapPropertyName,
                Is.EqualTo("gameplayInputMapId"));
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
