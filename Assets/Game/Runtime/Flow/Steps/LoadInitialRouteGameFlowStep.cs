using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using UnityEngine;
using UnityArchitect.GameFlow;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "LoadInitialRouteGameFlowStep",
        menuName = "Unity Architect/Game Flow/Steps/Load Initial Route")]
    public sealed class LoadInitialRouteGameFlowStep : GameFlowStep
    {
        public override async UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            IApplicationRouteStartup routing =
                context.GetRequiredService<IApplicationRouteStartup>();

            Progress<float> progress = new Progress<float>(value =>
                context.ReportProgress(
                    value,
                    routing.InitialRoute.LoadingMessageKey));

            await routing.LoadInitialRouteAsync(
                progress,
                cancellationToken);
        }
    }
}
