using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Scene
{
    public interface ISceneService
    {
        bool IsLoaded(
            string sceneId);

        bool IsContentActivated(
            string sceneId);

        bool IsInitialized(
            string sceneId);

        bool IsEntered(
            string sceneId);

        Task LoadAsync(
            SceneRequest request,
            CancellationToken cancellationToken = default);

        Task ActivateContentAsync(
            string sceneId,
            CancellationToken cancellationToken = default);

        Task SetAsActiveSceneAsync(
            string sceneId,
            CancellationToken cancellationToken = default);

        Task PrepareAsync(
            string sceneId,
            bool setAsActiveScene,
            CancellationToken cancellationToken = default);

        Task UnloadAsync(
            string sceneId,
            CancellationToken cancellationToken = default);
    }
}
