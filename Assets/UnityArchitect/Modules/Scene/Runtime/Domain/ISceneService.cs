using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Scene
{
    /// <summary>
    /// Loads, prepares and unloads scenes by id. Operations run one at a time.
    /// </summary>
    public interface ISceneService
    {
        /// <summary>Returns whether the scene is loaded.</summary>
        bool IsLoaded(string sceneId);

        /// <summary>Returns whether the scene content is activated.</summary>
        bool IsContentActivated(string sceneId);

        /// <summary>Returns whether the scene root is initialized.</summary>
        bool IsInitialized(string sceneId);

        /// <summary>Returns whether the scene root is entered.</summary>
        bool IsEntered(string sceneId);

        /// <summary>Loads a scene and, when requested, prepares it; a failed load is cleaned up.</summary>
        Task LoadAsync(SceneRequest request, CancellationToken cancellationToken = default);

        /// <summary>Activates a loaded scene.</summary>
        Task ActivateContentAsync(string sceneId, CancellationToken cancellationToken = default);

        /// <summary>Makes an initialized scene the active scene.</summary>
        Task SetAsActiveSceneAsync(string sceneId, CancellationToken cancellationToken = default);

        /// <summary>Activates and initializes a loaded scene, optionally making it active.</summary>
        Task PrepareAsync(string sceneId, bool setAsActiveScene, CancellationToken cancellationToken = default);

        /// <summary>Unloads the scene; persistent scenes cannot be unloaded.</summary>
        Task UnloadAsync(string sceneId, CancellationToken cancellationToken = default);
    }
}
