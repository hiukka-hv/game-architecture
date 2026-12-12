using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.Systems.IAP;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "InitializeIAPGameFlowStep",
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
                context.GetRequiredSharedService<IIAPService>();

            context.ReportProgress(0f, "Initializing purchases");
            await service.InitializeAsync(cancellationToken).AsUniTask();

            context.ReportProgress(0.75f, "Recovering pending purchases");
            await service.RetryPendingAsync(cancellationToken).AsUniTask();

            IAPServiceSnapshot snapshot = service.Current;
            context.ReportProgress(
                1f,
                snapshot.State == IAPServiceState.Ready
                    ? "Purchases ready"
                    : "Purchases available with limitations");
        }
    }
}
