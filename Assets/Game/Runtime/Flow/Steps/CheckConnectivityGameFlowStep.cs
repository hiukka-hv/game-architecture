using System;
using System.Threading;
using Cysharp.Threading.Tasks;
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

            if (!result.IsAllowed)
            {
                throw new InvalidOperationException(
                    string.IsNullOrWhiteSpace(result.Detail)
                        ? "The current route requires an online connection."
                        : result.Detail);
            }

            context.ReportProgress(
                1f,
                result.Decision == IConnectivityGate.AccessDecision.Degraded
                    ? "Connectivity unavailable; continuing in degraded mode"
                    : "Connectivity ready");
        }
    }
}
