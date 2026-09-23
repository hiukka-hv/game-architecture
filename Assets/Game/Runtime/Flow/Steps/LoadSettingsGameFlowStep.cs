using System.Threading;
using System;
using Cysharp.Threading.Tasks;
using Game.Settings;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.Systems.Save;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "LoadSettingsGameFlowStep",
        menuName = "Unity Architect/Game Flow/Steps/Load Settings")]
    public sealed class LoadSettingsGameFlowStep :
        GameFlowStep
    {
        [SerializeField]
        private string saveKey = "settings";

        public override void Validate()
        {
            try
            {
                SaveKeyValidator.Validate(saveKey);
            }
            catch (ArgumentException exception)
            {
                throw new InvalidOperationException(
                    $"Settings save key in game flow step '{name}' is invalid: " +
                    exception.Message,
                    exception);
            }
        }

        public override async UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            await context
                .GetRequiredSharedService<IGameSettingsPersistence>()
                .LoadAsync(
                    saveKey,
                    cancellationToken)
                .AsUniTask();
        }
    }
}
