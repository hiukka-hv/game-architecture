using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Audio;
using UnityArchitect.Systems.Haptics;
using UnityArchitect.Systems.Presentation;

namespace Game.Persistent
{
    internal sealed class GameUiSensoryFeedbackService :
        IUiSensoryFeedbackService
    {
        private readonly UiSensoryFeedbackProfile _profile;
        private readonly IAudioService _audio;
        private readonly IHapticsService _haptics;

        public GameUiSensoryFeedbackService(
            UiSensoryFeedbackProfile profile,
            IAudioService audio,
            IHapticsService haptics)
        {
            _profile = profile ??
                throw new ArgumentNullException(nameof(profile));
            _audio = audio ??
                throw new ArgumentNullException(nameof(audio));
            _haptics = haptics;
        }

        public async Task PlayAsync(
            UiSensoryFeedbackCue cue,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (cue == UiSensoryFeedbackCue.None ||
                !_profile.TryResolve(
                    cue,
                    out string audioAddress,
                    out bool playHaptics,
                    out HapticPattern hapticPattern))
            {
                return;
            }

            if (playHaptics)
            {
                _haptics?.TryPlay(hapticPattern);
            }

            if (!string.IsNullOrWhiteSpace(audioAddress))
            {
                await _audio.PlaySfxAsync(
                    audioAddress,
                    cancellationToken: cancellationToken);
            }
        }
    }
}
