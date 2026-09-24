using System;
using System.Threading.Tasks;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.Audio;

namespace Game.Debugging
{
    internal sealed class AudioDebugPageProvider : IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;
        private string _audioKey = string.Empty;
        private float _playbackVolume = 1f;
        private float _fadeDuration = 0.25f;
        private bool _loopMusic = true;

        public string Id => "audio";
        public string DisplayName => "Audio";
        public int Order => 30;

        public AudioDebugPageProvider(
            DebugServiceAccessor services)
        {
            _services = services
                ?? throw new ArgumentNullException(nameof(services));
        }

        public DebugPage CreatePage()
        {
            DebugPageBuilder builder =
                new DebugPageBuilder(Id, DisplayName)
                    .Header("Audio Service")
                    .Value(
                        "Available",
                        () => (_services.TryGetShared<IAudioService>() != null)
                            .ToString())
                    .TextField(
                        "Addressable Key",
                        () => _audioKey,
                        value =>
                            _audioKey =
                                (value ?? string.Empty).Trim())
                    .Header("Playback Options")
                    .Slider(
                        "Playback Volume",
                        0f,
                        1f,
                        () => _playbackVolume,
                        value => _playbackVolume = value)
                    .Slider(
                        "Music Fade Seconds",
                        0f,
                        5f,
                        () => _fadeDuration,
                        value => _fadeDuration = value)
                    .Toggle(
                        "Loop Music",
                        () => _loopMusic,
                        (value, token) =>
                        {
                            _loopMusic = value;
                            return Task.CompletedTask;
                        })
                    .Header("Channel State");

            foreach (AudioChannel channel in Enum.GetValues(typeof(AudioChannel)))
            {
                AudioChannel capturedChannel = channel;
                builder
                    .Slider(
                        $"{channel} Volume",
                        0f,
                        1f,
                        () => AudioServiceOrNull()?.GetVolume(capturedChannel) ?? 0f,
                        value => AudioServiceOrNull()?.SetVolume(capturedChannel, value))
                    .Toggle(
                        $"{channel} Muted",
                        () => AudioServiceOrNull()?.IsMuted(capturedChannel) ?? false,
                        (value, token) =>
                        {
                            AudioService().SetMuted(capturedChannel, value);
                            return Task.CompletedTask;
                        });
            }

            return builder
                .Button(
                    "Play Music",
                    token => AudioService().PlayMusicAsync(
                        RequireAudioKey(),
                        new MusicPlayOptions(
                            _playbackVolume,
                            _fadeDuration,
                            _loopMusic),
                        token))
                .Button(
                    "Play SFX",
                    token => AudioService().PlaySfxAsync(
                        RequireAudioKey(),
                        new SfxPlayOptions(
                            _playbackVolume),
                        token))
                .Button(
                    "Stop Music",
                    token => AudioService().StopMusicAsync(
                        _fadeDuration,
                        token))
                .Build();
        }

        private IAudioService AudioService() =>
            _services.GetShared<IAudioService>();

        private IAudioService AudioServiceOrNull() =>
            _services.TryGetShared<IAudioService>();

        private string RequireAudioKey()
        {
            if (string.IsNullOrWhiteSpace(_audioKey))
            {
                throw new InvalidOperationException("Audio key is empty.");
            }

            return _audioKey.Trim();
        }
    }

}
