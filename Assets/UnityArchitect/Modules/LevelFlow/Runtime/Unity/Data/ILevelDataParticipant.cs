using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Platforms.Unity.LevelFlow
{
    /// <summary>
    /// An object that stores part of a level in its JSON export. Implemented by a component under the level
    /// root; every member runs on the Unity main thread.
    /// </summary>
    public interface ILevelDataParticipant
    {
        /// <summary>A stable key, unique among the participants of one exported root.</summary>
        string DataKey { get; }

        /// <summary>Returns the JSON of this object's own data.</summary>
        string Capture();

        /// <summary>Applies JSON produced by <see cref="Capture"/>; values absent from it keep the prefab's.</summary>
        Task RestoreAsync(string json, CancellationToken cancellationToken);
    }
}
