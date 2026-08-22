using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Presentation
{
    public interface IUiFeedbackService
    {
        Task PlayAsync(
            UiFeedbackCue cue,
            CancellationToken cancellationToken = default);
    }
}
