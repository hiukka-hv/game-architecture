using System.Threading;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using UnityEngine;
using UnityArchitect.GameFlow;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "PrepareInitialRouteGameFlowStep",
        menuName = "Unity Architect/Game Flow/Steps/Prepare Initial Route")]
    public sealed class PrepareInitialRouteGameFlowStep : GameFlowStep
    {
        public override UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            return context
                .GetRequiredService<IApplicationRouteStartup>()
                .PrepareInitialRouteAsync(cancellationToken);
        }
    }
}
