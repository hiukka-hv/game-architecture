using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Splash;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.Platforms.Unity.Transition;

namespace Game.Flow
{
    [CreateAssetMenu(fileName = "PlaySplashEnterGameFlowStep", menuName = "Unity Architect/Game Flow/Steps/Play Splash Enter")]
    public sealed class PlaySplashEnterGameFlowStep : GameFlowStep
    {
        public override async UniTask ExecuteAsync(GameFlowContext context, CancellationToken cancellationToken = default)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            cancellationToken.ThrowIfCancellationRequested();
            ISplashFlow splashFlow = context.GetRequiredService<ISplashFlow>();
            ITransitionService transitionService = context.GetRequiredService<ITransitionService>();
            TransitionConfig transitionConfig = context.GetRequiredService<TransitionConfig>();
            transitionConfig.Validate();
            float revealDuration = transitionConfig.RevealDuration;

            await StartupTransitionExecution.RunAsync(splashFlow.PlayEnterAsync, RevealAfterFrameAsync, cancellationToken);

            async UniTask RevealAfterFrameAsync(CancellationToken token)
            {
                await UniTask.NextFrame(token);
                token.ThrowIfCancellationRequested();
                await transitionService.RevealAsync(revealDuration, token);
            }
        }
    }
}
