using System.Linq;
using Game.Gameplay;
using Game.Mission;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.OnScreen;

namespace Game.Tests.Mission
{
    public sealed class MissionWorldCompositionTests
    {
        private const string InputActionsPath =
            "Assets/Game/LevelBase/Gameplay/Configs/GameplayInputActions.inputactions";
        private const string GameplayScreenPath =
            "Assets/Game/LevelBase/Gameplay/Flow/Prefabs/" +
            "GameplayScreen.prefab";
        private const string LevelPath =
            "Assets/Game/LevelBase/Gameplay/Examples/Mission/Prefabs/Levels/MissionLevel1.prefab";
        private const string HudPath =
            "Assets/Game/LevelBase/Gameplay/Examples/Mission/Prefabs/Hud/MissionHud.prefab";
        private const string MovementJoystickPath =
            "Assets/Game/LevelBase/Gameplay/Examples/Mission/Prefabs/Controls/" +
            "MovementJoystick.prefab";
        private const string PlayerPath =
            "Assets/Game/LevelBase/Gameplay/Examples/Mission/Prefabs/World/" +
            "PlayerCharacter.prefab";
        private const string ContentGroupPath =
            "Assets/AddressableAssetsData/AssetGroups/" +
            "Gameplay.asset";

        [Test]
        public void GameplayInput_WhenImported_ProvidesDeviceNeutralMovement()
        {
            InputActionAsset input =
                AssetDatabase.LoadAssetAtPath<InputActionAsset>(
                    InputActionsPath);
            Assert.That(input, Is.Not.Null);

            InputActionMap gameplay = input.FindActionMap("Gameplay", true);
            InputAction move = gameplay.FindAction("Move", true);
            Assert.That(move.expectedControlType, Is.EqualTo("Vector2"));

            string[] paths = move.bindings
                .Where(binding => !binding.isComposite)
                .Select(binding => binding.effectivePath)
                .ToArray();
            Assert.That(paths, Does.Contain("<Gamepad>/leftStick"));
            Assert.That(
                move.bindings.Any(binding => binding.name == "WASD"),
                Is.True);
            Assert.That(
                move.bindings.Any(binding => binding.name == "Arrows"),
                Is.True);
        }

        [Test]
        public void GameplayScreen_WhenImported_OwnsWorldRootsAndTheModeHudOwnsTheJoystick()
        {
            GameObject screen = LoadPrefab(GameplayScreenPath);
            GameplaySceneContext context =
                screen.GetComponent<GameplaySceneContext>();
            Assert.That(context, Is.Not.Null);
            Assert.DoesNotThrow(context.ValidateConfiguration);
            Assert.That(context.LevelRoot.name, Is.EqualTo("ContentRoot"));
            Assert.That(context.PlayerRoot.name, Is.EqualTo("PlayerRoot"));
            Assert.That(
                context.RuntimeEntitiesRoot.name,
                Is.EqualTo("RuntimeEntities"));

            Assert.That(screen.GetComponentInChildren<OnScreenStick>(true), Is.Null,
                "Mode controls belong to the mode's level, not the shared screen.");
            Assert.That(context.ModeHudRoot.name, Is.EqualTo("ModeHudRoot"));
            GameObject level = LoadPrefab(LevelPath);
            Assert.That(level.GetComponentInChildren<OnScreenStick>(true), Is.Null,
                "Levels hold level content only; the mode's HUD is shared by every level.");
            Assert.That(level.GetComponentInChildren<MissionHudView>(true), Is.Null);
            GameObject hud = LoadPrefab(HudPath);
            Assert.DoesNotThrow(hud.GetComponent<MissionHudView>().ValidateConfiguration);
            Assert.That(AssetDatabase.LoadAssetAtPath<MissionModeConfig>(
                "Assets/Game/LevelBase/Gameplay/Examples/Mission/Configs/MissionModeConfig.asset").HudAddress, Is.EqualTo("MissionHud"));
            StringAssert.Contains("m_Address: MissionHud", System.IO.File.ReadAllText(ContentGroupPath));
            OnScreenStick joystick =
                hud.GetComponentInChildren<OnScreenStick>(true);
            Assert.That(joystick, Is.Not.Null);
            Assert.That(joystick.controlPath, Is.EqualTo("<Gamepad>/leftStick"));
            Assert.That(
                PrefabUtility.GetCorrespondingObjectFromOriginalSource(
                    joystick.transform.parent.gameObject),
                Is.SameAs(LoadPrefab(MovementJoystickPath)));
        }

        [Test]
        public void PlayerCharacter_WhenImported_IsConfiguredAndAddressable()
        {
            GameObject player = LoadPrefab(PlayerPath);
            GameplayPlayerMotor motor =
                player.GetComponent<GameplayPlayerMotor>();
            Assert.That(motor, Is.Not.Null);
            Assert.That(motor.Body, Is.SameAs(player.transform));

            AssertAddressable(
                "53e08febe4d54897b832126da6a5b9e1",
                "PlayerCharacter");
        }

        private static GameObject LoadPrefab(string path)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.That(prefab, Is.Not.Null, $"Missing prefab at '{path}'.");
            return prefab;
        }

        private static void AssertAddressable(string guid, string address)
        {
            Object group = AssetDatabase.LoadMainAssetAtPath(ContentGroupPath);
            Assert.That(group, Is.Not.Null);
            SerializedProperty entries = new SerializedObject(group)
                .FindProperty("m_SerializeEntries");
            Assert.That(entries, Is.Not.Null);

            for (int index = 0; index < entries.arraySize; index++)
            {
                SerializedProperty entry =
                    entries.GetArrayElementAtIndex(index);
                if (entry.FindPropertyRelative("m_GUID").stringValue != guid)
                {
                    continue;
                }

                Assert.That(
                    entry.FindPropertyRelative("m_Address").stringValue,
                    Is.EqualTo(address));
                return;
            }

            Assert.Fail($"Addressable GUID '{guid}' is not registered.");
        }
    }
}
