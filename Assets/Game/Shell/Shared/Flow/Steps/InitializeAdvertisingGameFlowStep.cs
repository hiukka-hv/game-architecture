using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.Systems.Advertising;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "InitializeAdvertisingGameFlowStep",
        menuName =
            "Unity Architect/Game Flow/Steps/Initialize Advertising")]
    public sealed class InitializeAdvertisingGameFlowStep : GameFlowStep
    {
        public override async UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            IAdvertisingService service =
                context.GetRequiredSharedService<IAdvertisingService>();

            context.ReportProgress(0f, "Preparing Advertising");
            await service.InitializeAsync(cancellationToken).AsUniTask();

            AdvertisingServiceSnapshot snapshot = service.Current;
            context.ReportProgress(
                1f,
                snapshot.State == AdvertisingServiceState.Ready
                    ? "Advertising ready"
                    : "Advertising fallback ready");
        }
    }
}
