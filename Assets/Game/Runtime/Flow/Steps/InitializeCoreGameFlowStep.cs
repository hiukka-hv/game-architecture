using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.Systems.Startup;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "InitializeCoreStep",
        menuName = "Unity Architect/Game Flow/Steps/Initialize Core")]
    public sealed class InitializeCoreGameFlowStep :
        GameFlowStep
    {
        public override UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            return context
                .GetRequiredService<ICoreStartupService>()
                .InitializeAsync(cancellationToken)
                .AsUniTask();
        }
    }
}
