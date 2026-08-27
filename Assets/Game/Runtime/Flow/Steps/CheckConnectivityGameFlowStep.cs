using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Persistent.ApplicationUi.Connectivity;
using Game.Persistent.Network;
using UnityEngine;
using UnityArchitect.GameFlow;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "CheckConnectivityGameFlowStep",
        menuName = "Game/Game Flow/Steps/Check Connectivity")]
    public sealed class CheckConnectivityGameFlowStep : GameFlowStep
    {
        [SerializeField]
        private ConnectivityAccessPolicy accessPolicy;

        public override void Validate()
        {
            Require(accessPolicy, nameof(accessPolicy)).Validate();
        }

        public override async UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            cancellationToken.ThrowIfCancellationRequested();
            context.ReportProgress(0f, "Checking connectivity");

            IConnectivityGate.AccessResult result = await context
                .GetRequiredService<IConnectivityGate>()
                .EvaluateAsync(accessPolicy, cancellationToken)
                .AsUniTask();

            if (result.Decision ==
                IConnectivityGate.AccessDecision.Blocked)
            {
                await context.GetRequiredService<
                        IApplicationConnectivityRequirement>()
                    .WaitUntilAllowedAsync(
                        accessPolicy,
                        cancellationToken);
            }

            context.ReportProgress(
                1f,
                result.Decision == IConnectivityGate.AccessDecision.Degraded
                    ? "Connectivity unavailable; continuing in degraded mode"
                    : "Connectivity ready");
        }
    }
}
