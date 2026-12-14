using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using UnityEngine;
using UnityArchitect.GameFlow;

namespace Game.Flow
{
    [CreateAssetMenu(fileName = "EnterInitialRouteGameFlowStep", menuName = "Unity Architect/Game Flow/Steps/Enter Initial Route")]
    public sealed class EnterInitialRouteGameFlowStep : GameFlowStep
    {
        public override UniTask ExecuteAsync(GameFlowContext context, CancellationToken cancellationToken = default)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            cancellationToken.ThrowIfCancellationRequested();
            return context.GetRequiredService<IApplicationRouteStartup>().EnterInitialRouteAsync(cancellationToken);
        }
    }
}
