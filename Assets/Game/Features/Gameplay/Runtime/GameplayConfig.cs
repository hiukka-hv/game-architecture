using System;
using UnityEngine;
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
        private GameScene loadingScene;

        [SerializeField]
        private GameScene gameplayScene;

        [Header("Addressable Content")]
        [SerializeField]
        private string levelAddress;

        [Header("Input")]
        [SerializeField]
        private string menuInputMapId = "Menu";

        [SerializeField]
        private string startActionId = "Start";

        [SerializeField]
        private string gameplayInputMapId = "Gameplay";

        [SerializeField]
        private string returnToMenuActionId = "ReturnToMenu";

        [Header("Loading Messages")]
        [SerializeField]
        private string enterLoadingMessage = "Preparing gameplay";

        [SerializeField]
        private string returnLoadingMessage = "Returning to menu";

        public GameScene MenuScene => menuScene;
        public GameScene LoadingScene => loadingScene;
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
            RequireScene(loadingScene, nameof(loadingScene));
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
                    loadingScene.Id,
                    StringComparison.Ordinal) ||
                string.Equals(
                    menuScene.Id,
                    gameplayScene.Id,
                    StringComparison.Ordinal) ||
                string.Equals(
                    loadingScene.Id,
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
