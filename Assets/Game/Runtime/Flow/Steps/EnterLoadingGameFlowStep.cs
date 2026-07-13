using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Loading;
using Game.Splash;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.GameFlow.Scene;
using UnityArchitect.Systems.Scene;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "EnterLoadingStep",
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
            Require(splashScene, nameof(splashScene))
                .Validate();

            Require(loadingScene, nameof(loadingScene))
                .Validate();
        }

        public override async UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            ISceneService sceneService =
                context.GetRequiredService<ISceneService>();

            ISplashFlow splashFlow =
                context.GetRequiredService<ISplashFlow>();

            ILoadingFlow loadingFlow =
                context.GetRequiredService<ILoadingFlow>();

            if (!sceneService.IsLoaded(loadingScene))
            {
                await sceneService
                    .LoadAsync(
                        loadingScene,
                        cancellationToken: cancellationToken)
                    .AsUniTask();
            }

            await sceneService
                .PrepareAsync(
                    loadingScene,
                    true,
                    cancellationToken)
                .AsUniTask();

            await loadingFlow.WaitUntilReadyAsync(
                cancellationToken);

            await UniTask.NextFrame(
                cancellationToken);

            await UniTask.WhenAll(
                splashFlow.PlayExitAsync(
                    cancellationToken),
                loadingFlow.ShowAsync(
                    cancellationToken));

            await UniTask.NextFrame(
                cancellationToken);

            if (sceneService.IsLoaded(splashScene))
            {
                await sceneService
                    .UnloadAsync(
                        splashScene,
                        cancellationToken)
                    .AsUniTask();
            }
        }
    }
}
