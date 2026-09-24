using System;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.Audio;
using UnityArchitect.Platforms.Unity.Audio;

namespace Game.Debugging
{
    internal sealed class AudioDebugPageProvider : IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;

        public AudioDebugPageProvider(DebugServiceAccessor services)
        {
            _services = services ?? throw new ArgumentNullException(nameof(services));
        }

        public string Id => "audio";
        public string DisplayName => "Audio";
        public int Order => 30;

        public DebugPage CreatePage()
        {
            DebugPageBuilder builder = new DebugPageBuilder(Id, DisplayName)
                .Value("Music", () => _services.GetShared<UnityAudioHost>().DescribePlayback())
                .Value("Sources", () => _services.GetShared<UnityAudioHost>().DescribeSources());
            foreach (AudioChannel channel in Enum.GetValues(typeof(AudioChannel)))
            {
                AudioChannel captured = channel;
                builder.Value(channel.ToString(), () =>
                {
                    IAudioService audio = _services.GetShared<IAudioService>();
                    return $"Volume {audio.GetVolume(captured):0.##} / " +
                        (audio.IsMuted(captured) ? "Muted" : "Unmuted");
                });
            }
            return builder.Build();
        }
    }
}
