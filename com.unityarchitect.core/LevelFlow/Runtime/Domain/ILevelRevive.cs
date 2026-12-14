using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.LevelFlow
{
    /// <summary>Optional mode capability that restores an existing, paused attempt.</summary>
    public interface ILevelRevive
    {
        bool CanRevive(LevelRun run);
        Task<bool> TryReviveAsync(LevelRun run, CancellationToken cancellationToken);
    }
}
