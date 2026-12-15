using System;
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
    [CreateAssetMenu(fileName = "EnterLoadingGameFlowStep", menuName = "Unity Architect/Game Flow/Steps/Enter Loading")]
    public sealed class EnterLoadingGameFlowStep : GameFlowStep
    {
        [SerializeField]
        private GameScene splashScene;

        [SerializeField]
        private GameScene loadingScene;

        public override void Validate()
        {
            splashScene?.Validate();
            Require(loadingScene, nameof(loadingScene)).Validate();
        }

        public override async UniTask ExecuteAsync(GameFlowContext context, CancellationToken cancellationToken = default)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            cancellationToken.ThrowIfCancellationRequested();
            ISceneService sceneService = context.GetRequiredService<ISceneService>();
            ILoadingFlow loadingFlow = context.GetRequiredService<ILoadingFlow>();
            ITransitionService transitionService = context.GetRequiredService<ITransitionService>();
            TransitionConfig transitionConfig = context.GetRequiredService<TransitionConfig>();
            transitionConfig.Validate();
            float coverDuration = transitionConfig.CoverDuration;
            float revealDuration = transitionConfig.RevealDuration;
            GameScene splashScene = this.splashScene == null
                ? null
                : SplashSceneReplacement.Resolve(context, this.splashScene);
            bool hasSplash = splashScene != null && sceneService.IsLoaded(splashScene);
            GameScene loadingScene = StartupLoadingSceneReplacement.Resolve(context, this.loadingScene);

            if (!sceneService.IsInitialized(loadingScene))
            {
                throw new InvalidOperationException($"Loading scene '{loadingScene.Id}' must be prepared before entering the Loading phase.");
            }

            await loadingFlow.WaitUntilReadyAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (hasSplash)
            {
                ISplashFlow splashFlow = context.GetRequiredService<ISplashFlow>();
                await StartupTransitionExecution.RunAsync(
                    splashFlow.PlayExitAsync, token => transitionService.CoverAsync(coverDuration, token), cancellationToken);
            }
            else
            {
                await transitionService.CoverAsync(coverDuration, cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            await sceneService.SetAsActiveSceneAsync(loadingScene, cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();
            await loadingFlow.ShowAsync(cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();
            if (hasSplash && sceneService.IsLoaded(splashScene))
            {
                await sceneService.UnloadAsync(splashScene, cancellationToken).AsUniTask();
            }

            cancellationToken.ThrowIfCancellationRequested();
            await UniTask.NextFrame(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            await transitionService.RevealAsync(revealDuration, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
        }
    }
}
