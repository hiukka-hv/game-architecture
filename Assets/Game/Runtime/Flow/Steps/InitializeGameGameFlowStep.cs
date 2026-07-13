using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.Systems.Startup;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "InitializeGameStep",
        menuName = "Unity Architect/Game Flow/Steps/Initialize Game")]
    public sealed class InitializeGameGameFlowStep :
        GameFlowStep
    {
        public override UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            return context
                .GetRequiredService<IGameStartupService>()
                .InitializeAsync(cancellationToken)
                .AsUniTask();
        }
    }
}
