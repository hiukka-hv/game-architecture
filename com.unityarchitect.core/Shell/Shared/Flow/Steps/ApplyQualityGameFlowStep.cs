using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Persistent;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.Systems.Quality;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "ApplyQualityGameFlowStep",
        menuName = "Unity Architect/Game Flow/Steps/Apply Quality")]
    public sealed class ApplyQualityGameFlowStep : GameFlowStep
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
            context.ReportProgress(0f, "Applying quality settings");

            QualityApplyResult result = context
                .GetRequiredSharedService<QualitySettingsSynchronizer>()
                .Activate(cancellationToken);

            context.ReportProgress(
                1f,
                result == QualityApplyResult.Unchanged
                    ? "Quality settings already active"
                    : "Quality settings applied");

            return UniTask.CompletedTask;
        }
    }
}
