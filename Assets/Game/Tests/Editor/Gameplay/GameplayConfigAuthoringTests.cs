using System.Reflection;
using Game.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Input;
using UnityArchitect.Platforms.Unity.Resource;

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
            FieldInfo menuMap = typeof(GameplayConfig).GetField(
                "menuInputMapId",
                Flags);
            FieldInfo startAction = typeof(GameplayConfig).GetField(
                "startActionId",
                Flags);
            FieldInfo gameplayMap = typeof(GameplayConfig).GetField(
                "gameplayInputMapId",
                Flags);
            FieldInfo returnAction = typeof(GameplayConfig).GetField(
                "returnToMenuActionId",
                Flags);

            ResourceAddressAttribute levelAttribute =
                level.GetCustomAttribute<ResourceAddressAttribute>();
            Assert.That(levelAttribute, Is.Not.Null);
            Assert.That(levelAttribute.AssetType, Is.EqualTo(typeof(GameObject)));
            Assert.That(
                levelAttribute.AddressPrefix,
                Is.EqualTo("gameplay/levels/"));
            Assert.That(
                menuMap.GetCustomAttribute<InputMapIdAttribute>(),
                Is.Not.Null);
            Assert.That(
                gameplayMap.GetCustomAttribute<InputMapIdAttribute>(),
                Is.Not.Null);
            Assert.That(
                startAction.GetCustomAttribute<InputActionIdAttribute>()
                    .MapPropertyName,
                Is.EqualTo("menuInputMapId"));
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
