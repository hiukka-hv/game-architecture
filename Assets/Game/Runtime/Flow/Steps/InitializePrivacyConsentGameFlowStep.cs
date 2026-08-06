using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.Systems.Privacy;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "InitializePrivacyConsentStep",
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
                context.GetRequiredService<IPrivacyConsentService>();

            context.ReportProgress(0f, "Checking Privacy Consent");
            await service.InitializeAsync(cancellationToken).AsUniTask();

            PrivacyConsentServiceSnapshot snapshot = service.Current;
            context.ReportProgress(
                1f,
                snapshot.State == PrivacyConsentServiceState.Ready
                    ? "Privacy consent ready"
                    : "Privacy consent requires attention");
        }
    }
}
