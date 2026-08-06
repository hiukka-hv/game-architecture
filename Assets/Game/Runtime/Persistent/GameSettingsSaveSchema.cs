using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Settings;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Save;

namespace Game.Persistent
{
    internal sealed class GameSettingsSaveSchema : ISceneServiceLifetime
    {
        public const int CurrentVersion = 2;

        private readonly ISaveMigrationRegistry _migrations;
        private readonly GameSettingsDefaults _defaults;
        private bool _initialized;

        public GameSettingsSaveSchema(
            ISaveMigrationRegistry migrations,
            GameSettingsDefaults defaults)
        {
            _migrations = migrations
                ?? throw new ArgumentNullException(nameof(migrations));
            _defaults = defaults
                ?? throw new ArgumentNullException(nameof(defaults));
        }

        public UniTask InitializeAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (_initialized)
            {
                return UniTask.CompletedTask;
            }

            // Existing unwrapped settings saves are schema 0. The first
            // version only introduces the envelope, so the data is unchanged.
            _migrations.Register<GameSettingsData>(
                0,
                1,
                value => value);

            _migrations.Register<GameSettingsData>(
                1,
                CurrentVersion,
                AddQualityPreset);

            _initialized = true;
            return UniTask.CompletedTask;
        }

        public UniTask ShutdownAsync(
            CancellationToken cancellationToken = default)
        {
            return UniTask.CompletedTask;
        }

        private GameSettingsData AddQualityPreset(GameSettingsData value)
        {
            if (value == null)
            {
                throw new InvalidOperationException(
                    "Settings schema 1 migration received no data.");
            }

            value.QualityPresetId =
                GameSettingsValueValidator.NormalizeLoadedQualityPresetId(
                    value.QualityPresetId,
                    _defaults.QualityPresetId);
            return value;
        }
    }
}
