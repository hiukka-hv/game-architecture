using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Presentation
{
    public interface IUiSensoryFeedbackService
    {
        Task PlayAsync(
            UiSensoryFeedbackCue cue,
            CancellationToken cancellationToken = default);
    }
}
