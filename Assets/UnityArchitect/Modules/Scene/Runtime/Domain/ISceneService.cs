using System;
using System.Collections.Generic;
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

        /// <summary>Returns how far the scene has progressed, or <see cref="SceneState.Unloaded"/>.</summary>
        SceneState GetState(string sceneId);

        /// <summary>The id of the active scene, or null when none was activated through this service.</summary>
        string ActiveSceneId { get; }

        /// <summary>The ids of the loaded scenes in the order they were loaded.</summary>
        IReadOnlyList<string> LoadedSceneIds { get; }

        /// <summary>
        /// Raised after a scene changes state. Handlers run outside the service's locks, after the operation released
        /// its turn, and a failing handler is reported without stopping the others.
        /// </summary>
        event Action<SceneStateChange> SceneStateChanged;

        /// <summary>Raised with the new active scene id, or null, after the active scene changes.</summary>
        event Action<string> ActiveSceneChanged;

        /// <summary>Loads a scene and, when requested, prepares it; a failed load is cleaned up.</summary>
        Task LoadAsync(SceneRequest request, CancellationToken cancellationToken = default);

        /// <summary>Activates a loaded scene; the single step of <see cref="PrepareAsync"/> without making it active.</summary>
        Task ActivateContentAsync(string sceneId, CancellationToken cancellationToken = default);

        /// <summary>Makes an initialized scene the active scene.</summary>
        Task SetAsActiveSceneAsync(string sceneId, CancellationToken cancellationToken = default);

        /// <summary>Activates and initializes a loaded scene, optionally making it active.</summary>
        Task PrepareAsync(string sceneId, bool setAsActiveScene, CancellationToken cancellationToken = default);

        /// <summary>Unloads the scene; persistent scenes cannot be unloaded.</summary>
        Task UnloadAsync(string sceneId, CancellationToken cancellationToken = default);
    }
}
