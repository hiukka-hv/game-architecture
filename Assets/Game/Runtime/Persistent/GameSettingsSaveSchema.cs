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
        public const int CurrentVersion = 1;

        private readonly ISaveMigrationRegistry _migrations;
        private bool _initialized;

        public GameSettingsSaveSchema(
            ISaveMigrationRegistry migrations)
        {
            _migrations = migrations
                ?? throw new ArgumentNullException(nameof(migrations));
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
                CurrentVersion,
                value => value);

            _initialized = true;
            return UniTask.CompletedTask;
        }

        public UniTask ShutdownAsync(
            CancellationToken cancellationToken = default)
        {
            return UniTask.CompletedTask;
        }
    }
}
