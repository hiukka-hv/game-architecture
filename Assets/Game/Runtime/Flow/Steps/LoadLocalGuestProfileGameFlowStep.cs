using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Configuration;
using Game.Persistent;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "LoadLocalGuestProfileGameFlowStep",
        menuName = "Game/Game Flow/Steps/Load Local Guest Profile")]
    public sealed class LoadLocalGuestProfileGameFlowStep : GameFlowStep
    {
        public override async UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            GameRuntimeMode mode = context.GetRequiredService<GameRuntimeOptions>().Mode;
            PlayerProgressProfile profile = await context.GetRequiredSharedService<LocalGuestProfileStore>()
                .OpenAsync(mode, cancellationToken).AsUniTask();
            await context.GetRequiredSharedService<GamePlayerProgressService>()
                .OpenAsync(profile, initializeIfMissing: true, cancellationToken: cancellationToken).AsUniTask();
        }
    }
}
