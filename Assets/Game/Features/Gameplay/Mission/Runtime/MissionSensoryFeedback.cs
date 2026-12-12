using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Presentation;
using Game.Gameplay;

namespace Game.Mission
{
    internal sealed class MissionSensoryFeedback
    {
        private readonly IUiSensoryFeedbackService _feedback;

        public MissionSensoryFeedback(IUiSensoryFeedbackService feedback)
        {
            _feedback = feedback
                ?? throw new ArgumentNullException(nameof(feedback));
        }

        internal Task PlayCollectedAsync(
            CancellationToken cancellationToken = default) =>
            _feedback.PlayAsync(
                UiSensoryFeedbackCue.Selection,
                cancellationToken);

        internal Task PlayWarningAsync(
            CancellationToken cancellationToken = default) =>
            _feedback.PlayAsync(
                UiSensoryFeedbackCue.Warning,
                cancellationToken);

        internal Task PlayResultAsync(
            bool isSuccessful,
            CancellationToken cancellationToken = default) =>
            _feedback.PlayAsync(
                isSuccessful
                    ? UiSensoryFeedbackCue.Success
                    : UiSensoryFeedbackCue.Error,
                cancellationToken);
    }
}
