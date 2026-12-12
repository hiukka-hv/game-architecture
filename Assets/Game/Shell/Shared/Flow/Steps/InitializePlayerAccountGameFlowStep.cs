using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Persistent;
using UnityEngine;
using UnityArchitect.GameFlow;

namespace Game.Flow
{
    [CreateAssetMenu(fileName = "InitializePlayerAccountGameFlowStep",
        menuName = "Game/Game Flow/Steps/Initialize Player Account")]
    public sealed class InitializePlayerAccountGameFlowStep : GameFlowStep
    {
        public override UniTask ExecuteAsync(GameFlowContext context, CancellationToken cancellationToken = default)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }
            cancellationToken.ThrowIfCancellationRequested();
            context.GetRequiredSharedService<GamePlayerAccountService>().Start();
            return UniTask.CompletedTask;
        }
    }
}
