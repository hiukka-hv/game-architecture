using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace UnityArchitect.Platforms.Unity.Bootstrap
{
    public interface IInitialSceneReleaseService
    {
        bool IsReleased { get; }

        UniTask ReleaseAsync(
            CancellationToken cancellationToken = default);
    }

    internal sealed class UnityInitialSceneReleaseService :
        IInitialSceneReleaseService
    {
        private readonly UnityScene _initialScene;
        private bool _releaseStarted;
        private UniTask _releaseTask;

        public bool IsReleased =>
            !_initialScene.IsValid() ||
            !_initialScene.isLoaded;

        public UnityInitialSceneReleaseService(
            UnityScene initialScene)
        {
            if (!initialScene.IsValid())
            {
                throw new ArgumentException(
                    "Initial scene must be valid.",
                    nameof(initialScene));
            }

            _initialScene = initialScene;
        }

        public UniTask ReleaseAsync(
            CancellationToken cancellationToken = default)
        {
            if (_releaseStarted)
            {
                return _releaseTask;
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (IsReleased)
            {
                return UniTask.CompletedTask;
            }

            if (SceneManager.GetActiveScene() == _initialScene)
            {
                throw new InvalidOperationException(
                    $"Initial scene '{_initialScene.name}' cannot be released " +
                    "while it is still the active scene.");
            }

            if (SceneManager.sceneCount <= 1)
            {
                throw new InvalidOperationException(
                    $"Initial scene '{_initialScene.name}' cannot be released " +
                    "before another scene is loaded.");
            }

            AsyncOperation operation =
                SceneManager.UnloadSceneAsync(_initialScene);

            if (operation == null)
            {
                throw new InvalidOperationException(
                    $"Unity did not create an unload operation for initial " +
                    $"scene '{_initialScene.name}'.");
            }

            _releaseStarted = true;
            _releaseTask = AwaitCommittedReleaseAsync(operation)
                .Preserve();

            return _releaseTask;
        }

        private static async UniTask AwaitCommittedReleaseAsync(
            AsyncOperation operation)
        {
            // Unity scene unloads cannot be cancelled after they start. Finish
            // the committed operation so callers never observe partial ownership.
            await operation.ToUniTask(
                cancellationToken: CancellationToken.None);
        }
    }
}
