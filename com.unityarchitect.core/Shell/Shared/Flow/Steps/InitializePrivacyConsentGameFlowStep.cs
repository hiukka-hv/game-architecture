using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.Systems.Privacy;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "InitializePrivacyConsentGameFlowStep",
        menuName =
            "Unity Architect/Game Flow/Steps/Initialize Privacy Consent")]
    public sealed class InitializePrivacyConsentGameFlowStep : GameFlowStep
    {
        public override async UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            IPrivacyConsentService service =
                context.GetRequiredSharedService<IPrivacyConsentService>();

            context.ReportProgress(0f, "Initializing Privacy");
            await service.InitializeAsync(cancellationToken).AsUniTask();

            PrivacyConsentServiceSnapshot snapshot = service.Current;
            context.ReportProgress(
                1f,
                snapshot.State == PrivacyConsentServiceState.Ready
                    ? "Privacy ready"
                    : "Privacy decision pending");
        }
    }
}
