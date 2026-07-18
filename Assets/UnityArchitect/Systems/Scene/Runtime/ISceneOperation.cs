using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Scene
{
    public interface ISceneOperation
    {
        string SceneId { get; }

        bool IsContentActivated { get; }

        bool IsInitialized { get; }

        bool IsEntered { get; }

        Task ActivateContentAsync(
            CancellationToken cancellationToken = default);

        Task SetAsActiveSceneAsync(
            CancellationToken cancellationToken = default);

        Task EnterAsync(
            CancellationToken cancellationToken = default);

        Task ExitAsync(
            CancellationToken cancellationToken = default);

        Task UnloadAsync(
            CancellationToken cancellationToken = default);
    }
}
