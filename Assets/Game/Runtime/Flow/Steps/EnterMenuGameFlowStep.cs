using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.GameFlow.Scene;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Scene;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "EnterMenuGameFlowStep",
        menuName = "Unity Architect/Game Flow/Steps/Enter Menu")]
    public sealed class EnterMenuGameFlowStep :
        GameFlowStep
    {
        [SerializeField]
        private GameScene loadingScene;

        [SerializeField]
        private GameScene menuScene;

        public override void Validate()
        {
            Require(loadingScene, nameof(loadingScene))
                .Validate();

            Require(menuScene, nameof(menuScene))
                .Validate();
        }

        public override async UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            TransitionConfig transitionConfig =
                context.GetRequiredService<TransitionConfig>();

            ISceneService sceneService =
                context.GetRequiredService<ISceneService>();

            ITransitionService transitionService =
                context.GetRequiredService<ITransitionService>();

            await transitionService.CoverAsync(
                transitionConfig.CoverDuration,
                cancellationToken);

            if (!sceneService.IsInitialized(menuScene))
            {
                throw new System.InvalidOperationException(
                    $"Menu scene '{menuScene.Id}' must be prepared during " +
                    "the loading phase before entering the menu.");
            }

            await sceneService
                .SetAsActiveSceneAsync(
                    menuScene,
                    cancellationToken)
                .AsUniTask();

            if (sceneService.IsLoaded(loadingScene))
            {
                await sceneService
                    .UnloadAsync(
                        loadingScene,
                        cancellationToken)
                    .AsUniTask();
            }

            await transitionService.RevealAsync(
                transitionConfig.RevealDuration,
                cancellationToken);
        }
    }
}
