using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Scene
{
    /// <summary>
    /// Optional loader capability for reporting normalized scene-load progress.
    /// </summary>
    public interface IProgressSceneLoader : ISceneLoader
    {
        Task<ISceneOperation> LoadAsync(
            SceneDefinition definition,
            IProgress<float> progress,
            CancellationToken cancellationToken = default);
    }
}
