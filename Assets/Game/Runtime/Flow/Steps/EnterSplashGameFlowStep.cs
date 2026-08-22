using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.GameFlow.Scene;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Scene;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "EnterSplashGameFlowStep",
        menuName = "Unity Architect/Game Flow/Steps/Enter Splash")]
    public sealed class EnterSplashGameFlowStep :
        GameFlowStep
    {
        [SerializeField]
        private GameScene splashScene;

        public override void Validate()
        {
            Require(splashScene, nameof(splashScene))
                .Validate();
        }

        public override async UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            ISceneService sceneService =
                context.GetRequiredService<ISceneService>();

            if (!sceneService.IsLoaded(splashScene))
            {
                await sceneService
                    .LoadAsync(
                        splashScene,
                        activateOnLoad: true,
                        setAsActiveScene: true,
                        cancellationToken)
                    .AsUniTask();

                return;
            }

            await sceneService
                .PrepareAsync(
                    splashScene,
                    true,
                    cancellationToken)
                .AsUniTask();
        }
    }
}
