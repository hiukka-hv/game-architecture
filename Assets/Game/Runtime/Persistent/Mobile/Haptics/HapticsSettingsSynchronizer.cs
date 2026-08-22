using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Settings;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Haptics;

namespace Game.Persistent
{
    internal sealed class HapticsSettingsSynchronizer :
        ISceneServiceLifetime
    {
        private readonly GameSettings _settings;
        private readonly IHapticsService _haptics;
        private bool _initialized;

        public HapticsSettingsSynchronizer(
            GameSettings settings,
            IHapticsService haptics)
        {
            _settings = settings
                ?? throw new ArgumentNullException(nameof(settings));
            _haptics = haptics
                ?? throw new ArgumentNullException(nameof(haptics));
        }

        public UniTask InitializeAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (_initialized)
            {
                return UniTask.CompletedTask;
            }

            _haptics.SetEnabled(_settings.VibrationEnabled);
            _settings.ChangedDetailed += OnSettingsChanged;
            _initialized = true;

            return UniTask.CompletedTask;
        }

        public UniTask ShutdownAsync(
            CancellationToken cancellationToken = default)
        {
            if (!_initialized)
            {
                return UniTask.CompletedTask;
            }

            _settings.ChangedDetailed -= OnSettingsChanged;
            _haptics.SetEnabled(false);
            _initialized = false;

            return UniTask.CompletedTask;
        }

        private void OnSettingsChanged(GameSettingsChange changes)
        {
            if ((changes & GameSettingsChange.Vibration) != 0)
            {
                _haptics.SetEnabled(_settings.VibrationEnabled);
            }
        }
    }
}
