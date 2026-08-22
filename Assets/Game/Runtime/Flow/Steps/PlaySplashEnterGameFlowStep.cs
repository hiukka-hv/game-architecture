using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Splash;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.Platforms.Unity.Transition;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "PlaySplashEnterGameFlowStep",
        menuName = "Unity Architect/Game Flow/Steps/Play Splash Enter")]
    public sealed class PlaySplashEnterGameFlowStep :
        GameFlowStep
    {
        public override async UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            ISplashFlow splashFlow =
                context.GetRequiredService<ISplashFlow>();

            ITransitionService transitionService =
                context.GetRequiredService<ITransitionService>();

            TransitionConfig transitionConfig =
                context.GetRequiredService<TransitionConfig>();

            UniTask splashEnterTask =
                splashFlow.PlayEnterAsync(
                    cancellationToken);

            await UniTask.NextFrame(
                cancellationToken);

            await UniTask.WhenAll(
                splashEnterTask,
                transitionService.RevealAsync(
                    transitionConfig.RevealDuration,
                    cancellationToken));
        }
    }
}
