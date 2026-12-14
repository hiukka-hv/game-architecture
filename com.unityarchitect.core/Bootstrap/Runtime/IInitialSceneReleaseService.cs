using System.Threading;
using Cysharp.Threading.Tasks;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace UnityArchitect.Platforms.Unity.Bootstrap
{
    /// <summary>Owns the initial scene unload on the Unity main thread.</summary>
    /// <remarks>
    /// Cancellation is checked before admission. Once admitted, every caller awaits the same terminal
    /// result without cancelling the committed unload or detaching its wait.
    /// </remarks>
    public interface IInitialSceneReleaseService
    {
        bool IsReleased { get; }

        UniTask ReleaseAsync(CancellationToken cancellationToken = default);
    }
}
