using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Loading;
using UnityEngine;
using UnityArchitect.GameFlow;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "WaitForLoadingStep",
        menuName = "Unity Architect/Game Flow/Steps/Wait For Loading")]
    public sealed class WaitForLoadingGameFlowStep :
        GameFlowStep
    {
        public override UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            return context
                .GetRequiredService<ILoadingFlow>()
                .WaitForMinimumDisplayDurationAsync(
                    cancellationToken);
        }
    }
}
