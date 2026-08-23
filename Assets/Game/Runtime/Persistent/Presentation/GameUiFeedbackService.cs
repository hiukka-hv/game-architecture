using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Audio;
using UnityArchitect.Systems.Haptics;
using UnityArchitect.Systems.Presentation;

namespace Game.Persistent
{
    internal sealed class GameUiFeedbackService : IUiFeedbackService
    {
        private readonly UiFeedbackConfig _config;
        private readonly IAudioService _audio;
        private readonly IHapticsService _haptics;

        public GameUiFeedbackService(
            UiFeedbackConfig config,
            IAudioService audio,
            IHapticsService haptics)
        {
            _config = config ??
                throw new ArgumentNullException(nameof(config));
            _audio = audio ??
                throw new ArgumentNullException(nameof(audio));
            _haptics = haptics;
        }

        public async Task PlayAsync(
            UiFeedbackCue cue,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (cue == UiFeedbackCue.None ||
                !_config.TryResolve(
                    cue,
                    out string audioKey,
                    out bool playHaptics,
                    out HapticPattern hapticPattern))
            {
                return;
            }

            if (playHaptics)
            {
                _haptics?.TryPlay(hapticPattern);
            }

            if (!string.IsNullOrWhiteSpace(audioKey))
            {
                await _audio.PlaySfxAsync(
                    audioKey,
                    cancellationToken: cancellationToken);
            }
        }
    }
}
