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
        fileName = "LoadSettingsStep",
        menuName = "Unity Architect/Game Flow/Steps/Load Settings")]
    public sealed class LoadSettingsGameFlowStep :
        GameFlowStep
    {
        [SerializeField]
        private string saveKey = "settings";

        public override void Validate()
        {
            if (string.IsNullOrWhiteSpace(saveKey))
            {
                throw new InvalidOperationException(
                    $"Game flow step '{name}' requires a settings save key.");
            }

            if (!string.Equals(
                    saveKey,
                    saveKey.Trim(),
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Settings save key in game flow step '{name}' cannot " +
                    "contain leading or trailing whitespace.");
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

            ISaveService saveService =
                context.GetRequiredService<ISaveService>();

            GameSettings settings =
                context.GetRequiredService<GameSettings>();

            SaveLoadResult<GameSettingsData> result =
                await saveService
                    .TryLoadAsync<GameSettingsData>(
                        saveKey,
                        cancellationToken)
                    .AsUniTask();

            switch (result.Status)
            {
                case SaveLoadStatus.Succeeded:
                    if (result.Value == null)
                    {
                        throw new InvalidOperationException(
                            "Settings load succeeded without a value.");
                    }

                    settings.Apply(result.Value);
                    return;

                case SaveLoadStatus.NotFound:
                    settings.ApplyDefaults();
                    return;

                case SaveLoadStatus.Corrupted:
                    Debug.LogWarning(
                        $"Settings save '{saveKey}' is corrupted; " +
                        "using defaults.");

                    settings.ApplyDefaults();
                    return;

                default:
                    throw new InvalidOperationException(
                        $"Unsupported settings load status " +
                        $"'{result.Status}'.");
            }
        }
    }
}
