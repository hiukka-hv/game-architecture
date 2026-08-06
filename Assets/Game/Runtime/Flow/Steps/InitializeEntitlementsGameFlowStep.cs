using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.Systems.Entitlements;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "InitializeEntitlementsStep",
        menuName =
            "Unity Architect/Game Flow/Steps/Initialize Entitlements")]
    public sealed class InitializeEntitlementsGameFlowStep : GameFlowStep
    {
        public override async UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            IEntitlementService service =
                context.GetRequiredService<IEntitlementService>();

            context.ReportProgress(0f, "Checking Entitlements");
            await service.InitializeAsync(cancellationToken).AsUniTask();

            EntitlementServiceSnapshot snapshot = service.Current;
            context.ReportProgress(
                1f,
                snapshot.State == EntitlementServiceState.Ready
                    ? "Entitlements ready"
                    : "Entitlements fallback ready");
        }
    }
}
