using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.GameFlow;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "StartOptionalServicesGameFlowStep",
        menuName = "Unity Architect/Game Flow/Steps/Start Optional Services")]
    public sealed class StartOptionalServicesGameFlowStep : GameFlowStep
    {
        public override UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            cancellationToken.ThrowIfCancellationRequested();

            OptionalServicesStartup startup =
                context.GetRequiredService<OptionalServicesStartup>();

            startup.Start(cancellationToken);

            return UniTask.CompletedTask;
        }
    }
}
