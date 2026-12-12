using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Loading;
using UnityEngine;
using UnityArchitect.GameFlow;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "LoadingGameFlowPhaseScope",
        menuName = "Unity Architect/Game Flow/Scopes/Loading")]
    public sealed class LoadingGameFlowPhaseScope :
        GameFlowPhaseScope
    {
        public override UniTask ExecuteAsync(
            Func<CancellationToken, UniTask> operation,
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            if (operation == null)
            {
                throw new ArgumentNullException(nameof(operation));
            }

            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            return context
                .GetRequiredService<ILoadingFlow>()
                .RunAsync(
                    operation,
                    cancellationToken);
        }
    }
}
