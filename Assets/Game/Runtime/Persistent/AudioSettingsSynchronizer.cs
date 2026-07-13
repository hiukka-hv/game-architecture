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

            ApplySettings();

            _settings.Changed += OnSettingsChanged;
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

            _settings.Changed -= OnSettingsChanged;
            _initialized = false;

            return UniTask.CompletedTask;
        }

        private void OnSettingsChanged()
        {
            ApplySettings();
        }

        private void ApplySettings()
        {
            _audio.SetVolume(
                AudioChannel.Master,
                _settings.MasterVolume);

            _audio.SetVolume(
                AudioChannel.Music,
                _settings.MusicVolume);

            _audio.SetVolume(
                AudioChannel.Sfx,
                _settings.SoundVolume);
        }
    }
}
