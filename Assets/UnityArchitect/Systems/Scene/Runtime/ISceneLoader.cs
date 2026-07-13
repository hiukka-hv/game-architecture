using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Scene
{
    public interface ISceneLoader
    {
        Task<ISceneOperation> LoadAsync(
            SceneDefinition definition,
            CancellationToken cancellationToken = default);
    }
}