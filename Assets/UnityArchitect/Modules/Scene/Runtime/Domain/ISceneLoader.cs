using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Scene
{
    /// <summary>
    /// Loads one scene and returns the operation that owns it.
    /// </summary>
    public interface ISceneLoader
    {
        /// <summary>Loads the scene without activating it.</summary>
        Task<ISceneOperation> LoadAsync(SceneDefinition definition, CancellationToken cancellationToken = default);
    }
}
