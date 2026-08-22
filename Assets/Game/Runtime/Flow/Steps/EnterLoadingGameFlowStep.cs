using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Loading;
using Game.Splash;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.GameFlow.Scene;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Scene;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "EnterLoadingGameFlowStep",
        menuName = "Unity Architect/Game Flow/Steps/Enter Loading")]
    public sealed class EnterLoadingGameFlowStep :
        GameFlowStep
    {
        [SerializeField]
        private GameScene splashScene;

        [SerializeField]
        private GameScene loadingScene;

        public override void Validate()
        {
            splashScene?.Validate();

            Require(loadingScene, nameof(loadingScene))
                .Validate();
        }

        public override async UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            ISceneService sceneService =
                context.GetRequiredService<ISceneService>();

            ILoadingFlow loadingFlow =
                context.GetRequiredService<ILoadingFlow>();

            ITransitionService transitionService =
                context.GetRequiredService<ITransitionService>();

            TransitionConfig transitionConfig =
                context.GetRequiredService<TransitionConfig>();

            bool hasSplash =
                splashScene != null &&
                sceneService.IsLoaded(splashScene);

            if (!sceneService.IsInitialized(loadingScene))
            {
                throw new System.InvalidOperationException(
                    $"Loading scene '{loadingScene.Id}' must be prepared " +
                    "before entering the Loading phase.");
            }

            await loadingFlow.WaitUntilReadyAsync(
                cancellationToken);

            if (hasSplash)
            {
                ISplashFlow splashFlow =
                    context.GetRequiredService<ISplashFlow>();

                await UniTask.WhenAll(
                    splashFlow.PlayExitAsync(
                        cancellationToken),
                    transitionService.CoverAsync(
                        transitionConfig.CoverDuration,
                        cancellationToken));
            }
            else
            {
                await transitionService.CoverAsync(
                    transitionConfig.CoverDuration,
                    cancellationToken);
            }

            await sceneService
                .SetAsActiveSceneAsync(
                    loadingScene,
                    cancellationToken);

            await loadingFlow.ShowAsync(
                cancellationToken);

            if (hasSplash &&
                sceneService.IsLoaded(splashScene))
            {
                await sceneService
                    .UnloadAsync(
                        splashScene,
                        cancellationToken)
                    .AsUniTask();
            }

            await UniTask.NextFrame(
                cancellationToken);

            await transitionService.RevealAsync(
                transitionConfig.RevealDuration,
                cancellationToken);
        }
    }
}
