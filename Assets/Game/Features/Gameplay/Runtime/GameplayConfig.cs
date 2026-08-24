using System;
using UnityEngine;
using UnityEngine.Serialization;
using UnityArchitect.Platforms.Unity.Input;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Gameplay
{
    [CreateAssetMenu(
        fileName = "GameplayConfig",
        menuName = "Unity Architect/Gameplay/Gameplay Config")]
    public sealed class GameplayConfig : ScriptableObject
    {
        [Header("Scenes")]
        [SerializeField]
        private GameScene menuScene;

        [SerializeField]
        [FormerlySerializedAs("loadingScene")]
        private GameScene navigationLoadingScene;

        [SerializeField]
        private GameScene gameplayScene;

        [Header("Addressable Content")]
        [SerializeField]
        [ResourceAddress(typeof(GameObject), "gameplay/levels/")]
        private string levelAddress;

        [Header("Input")]
        [SerializeField]
        [InputMapId]
        private string menuInputMapId = "Menu";

        [SerializeField]
        [InputActionId(nameof(menuInputMapId))]
        private string startActionId = "Start";

        [SerializeField]
        [InputMapId]
        private string gameplayInputMapId = "Gameplay";

        [SerializeField]
        [InputActionId(nameof(gameplayInputMapId))]
        private string returnToMenuActionId = "ReturnToMenu";

        [Header("Loading Messages")]
        [SerializeField]
        [LocalizationKey]
        private string enterLoadingMessage = "Preparing gameplay";

        [SerializeField]
        [LocalizationKey]
        private string returnLoadingMessage = "Returning to menu";

        public GameScene MenuScene => menuScene;
        public GameScene NavigationLoadingScene => navigationLoadingScene;
        public GameScene GameplayScene => gameplayScene;
        public string LevelAddress => levelAddress;
        public string MenuInputMapId => menuInputMapId;
        public string StartActionId => startActionId;
        public string GameplayInputMapId => gameplayInputMapId;
        public string ReturnToMenuActionId => returnToMenuActionId;
        public string EnterLoadingMessage => enterLoadingMessage;
        public string ReturnLoadingMessage => returnLoadingMessage;

        public void Validate()
        {
            RequireScene(menuScene, nameof(menuScene));
            RequireScene(
                navigationLoadingScene,
                nameof(navigationLoadingScene));
            RequireScene(gameplayScene, nameof(gameplayScene));

            ValidateValue(levelAddress, nameof(levelAddress));
            ValidateValue(menuInputMapId, nameof(menuInputMapId));
            ValidateValue(startActionId, nameof(startActionId));
            ValidateValue(gameplayInputMapId, nameof(gameplayInputMapId));
            ValidateValue(returnToMenuActionId, nameof(returnToMenuActionId));
            ValidateValue(enterLoadingMessage, nameof(enterLoadingMessage));
            ValidateValue(returnLoadingMessage, nameof(returnLoadingMessage));

            if (string.Equals(
                    menuScene.Id,
                    navigationLoadingScene.Id,
                    StringComparison.Ordinal) ||
                string.Equals(
                    menuScene.Id,
                    gameplayScene.Id,
                    StringComparison.Ordinal) ||
                string.Equals(
                    navigationLoadingScene.Id,
                    gameplayScene.Id,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Gameplay flow scenes must use distinct ids.");
            }
        }

        private static void RequireScene(
            GameScene scene,
            string fieldName)
        {
            if (scene == null)
            {
                throw new InvalidOperationException(
                    $"Gameplay scene field '{fieldName}' is not assigned.");
            }

            scene.Validate();
        }

        private static void ValidateValue(
            string value,
            string fieldName)
        {
            if (string.IsNullOrWhiteSpace(value) ||
                !string.Equals(
                    value,
                    value.Trim(),
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Gameplay field '{fieldName}' must contain a trimmed value.");
            }
        }
    }
}
