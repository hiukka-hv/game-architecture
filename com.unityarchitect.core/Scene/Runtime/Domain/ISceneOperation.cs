using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Scene
{
    /// <summary>
    /// A loaded scene and the steps that bring it into and out of use.
    /// </summary>
    public interface ISceneOperation
    {
        /// <summary>Gets the id of the scene.</summary>
        string SceneId { get; }

        /// <summary>Gets whether Unity activated the scene content.</summary>
        bool IsContentActivated { get; }

        /// <summary>Gets whether the scene root finished initializing.</summary>
        bool IsInitialized { get; }

        /// <summary>Gets whether the scene root is entered.</summary>
        bool IsEntered { get; }

        /// <summary>Activates the content and initializes the scene root.</summary>
        Task ActivateContentAsync(CancellationToken cancellationToken = default);

        /// <summary>Makes the scene the active Unity scene.</summary>
        Task SetAsActiveSceneAsync(CancellationToken cancellationToken = default);

        /// <summary>Enters the scene root.</summary>
        Task EnterAsync(CancellationToken cancellationToken = default);

        /// <summary>Exits the scene root.</summary>
        Task ExitAsync(CancellationToken cancellationToken = default);

        /// <summary>Shuts the root down and unloads the scene.</summary>
        Task UnloadAsync(CancellationToken cancellationToken = default);
    }
}
