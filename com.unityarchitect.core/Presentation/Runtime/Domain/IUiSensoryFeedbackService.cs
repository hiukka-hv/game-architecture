using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Presentation
{
    /// <summary>
    /// Plays the haptic or audio feedback that goes with a UI action.
    /// </summary>
    public interface IUiSensoryFeedbackService
    {
        /// <summary>Plays the feedback for the cue and completes when it ends or is cancelled.</summary>
        Task PlayAsync(UiSensoryFeedbackCue cue, CancellationToken cancellationToken = default);
    }
}
