using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.GameFlow.Scene;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Scene;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Stopwatch = System.Diagnostics.Stopwatch;
#endif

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
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Stopwatch timing = Stopwatch.StartNew();
            string route = "load";
            bool completed = false;
#endif
            ISceneService sceneService =
                context.GetRequiredService<ISceneService>();
            GameScene splashScene = SplashSceneReplacement.Resolve(context, this.splashScene);

            try
            {
                if (!sceneService.IsLoaded(splashScene))
                {
                    await sceneService
                        .LoadAsync(
                            splashScene,
                            activateOnLoad: true,
                            setAsActiveScene: true,
                            cancellationToken)
                        .AsUniTask();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    completed = true;
#endif
                    return;
                }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
                route = "prepare-existing";
#endif
                await sceneService
                    .PrepareAsync(
                        splashScene,
                        true,
                        cancellationToken)
                    .AsUniTask();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                completed = true;
#endif
            }
            finally
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                Debug.Log($"[SplashTiming] step route={route} completed={completed} " +
                          $"elapsedMs={timing.ElapsedMilliseconds}");
#endif
            }
        }
    }
}
