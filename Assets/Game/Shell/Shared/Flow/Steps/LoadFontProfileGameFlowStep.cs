using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.Systems.Resource;

namespace Game.Flow
{
    /// <summary>Loads the font profile before the first scene with localized text.</summary>
    [CreateAssetMenu(
        fileName = "LoadFontProfileGameFlowStep",
        menuName = "Unity Architect/Game Flow/Steps/Load Font Profile")]
    public sealed class LoadFontProfileGameFlowStep : GameFlowStep
    {
        public override async UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            await context.GetRequiredService<GameFontProfile>()
                .LoadAsync(context.GetRequiredService<IResourceService>(), cancellationToken)
                .AsUniTask();
        }
    }
}
