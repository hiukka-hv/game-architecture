using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.Systems.IAP;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "InitializeIAPStep",
        menuName = "Unity Architect/Game Flow/Steps/Initialize IAP")]
    public sealed class InitializeIAPGameFlowStep : GameFlowStep
    {
        public override async UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            IIAPService service =
                context.GetRequiredService<IIAPService>();

            context.ReportProgress(0f, "Connecting to Store");

            await service
                .InitializeAsync(cancellationToken)
                .AsUniTask();

            IAPServiceSnapshot snapshot = service.Current;
            context.ReportProgress(
                1f,
                snapshot.State == IAPServiceState.Ready
                    ? "Store ready"
                    : "Store fallback ready");
        }
    }
}
