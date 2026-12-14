using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.LevelFlow
{
    /// <summary>Persists wins by run ID and resolves the next selection after a successful commit.</summary>
    public interface ILevelProgression
    {
        /// <summary>Returns the next selection, or null when the mode is complete.</summary>
        Task<LevelSelection> CommitWinAsync(LevelRun run, CancellationToken cancellationToken);
    }
}
