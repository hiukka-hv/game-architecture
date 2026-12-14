using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace UnityArchitect.Platforms.Unity.Scene
{
    /// <summary>
    /// Entry point inside a scene that initializes its services and presenters.
    /// </summary>
    public interface ISceneRoot
    {
        /// <summary>Gets whether initialization finished.</summary>
        bool IsInitialized { get; }

        /// <summary>Gets whether the scene is entered.</summary>
        bool IsEntered { get; }

        /// <summary>Creates the scene services and initializes the presenters.</summary>
        UniTask InitializeAsync(IServiceProvider serviceProvider, CancellationToken cancellationToken = default);

        /// <summary>Starts the scene.</summary>
        UniTask EnterAsync(CancellationToken cancellationToken = default);

        /// <summary>Stops the scene.</summary>
        UniTask ExitAsync(CancellationToken cancellationToken = default);

        /// <summary>Releases everything the root created.</summary>
        UniTask ShutdownAsync(CancellationToken cancellationToken = default);
    }
}
