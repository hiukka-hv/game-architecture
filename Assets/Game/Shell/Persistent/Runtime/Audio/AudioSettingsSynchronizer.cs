using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Settings;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Audio;

namespace Game.Persistent
{
    internal sealed class AudioSettingsSynchronizer :
        ISceneServiceLifetime
    {
        private readonly GameSettings _settings;
        private readonly IAudioService _audio;

        private bool _initialized;

        public AudioSettingsSynchronizer(
            GameSettings settings,
            IAudioService audio)
        {
            _settings = settings
                ?? throw new ArgumentNullException(nameof(settings));

            _audio = audio
                ?? throw new ArgumentNullException(nameof(audio));
        }

        public UniTask InitializeAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (_initialized)
            {
                return UniTask.CompletedTask;
            }

            ApplySettings(GameSettingsChange.Audio);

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
            _initialized = false;

            return UniTask.CompletedTask;
        }

        private void OnSettingsChanged(GameSettingsChange changes)
        {
            if ((changes & GameSettingsChange.Audio) != 0)
            {
                ApplySettings(changes);
            }
        }

        private void ApplySettings(GameSettingsChange changes)
        {
            if ((changes & GameSettingsChange.MasterVolume) != 0)
            {
                _audio.SetVolume(
                    AudioChannel.Master,
                    _settings.MasterVolume);
            }

            if ((changes & GameSettingsChange.MusicVolume) != 0)
            {
                _audio.SetVolume(
                    AudioChannel.Music,
                    _settings.MusicVolume);
            }

            if ((changes & GameSettingsChange.SoundVolume) != 0)
            {
                _audio.SetVolume(
                    AudioChannel.Sfx,
                    _settings.SoundVolume);
            }
        }
    }
}
