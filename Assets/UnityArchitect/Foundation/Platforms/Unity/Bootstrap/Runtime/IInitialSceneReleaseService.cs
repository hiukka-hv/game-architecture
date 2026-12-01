using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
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

    internal sealed class UnityInitialSceneReleaseService : IInitialSceneReleaseService
    {
        private readonly Func<bool> _isReleased;
        private readonly Action _validateRelease;
        private readonly Func<UniTask> _unload;
        private UniTaskCompletionSource _releaseCompletion;

        public bool IsReleased => _isReleased();

        public UnityInitialSceneReleaseService(UnityScene initialScene)
        {
            if (!initialScene.IsValid())
            {
                throw new ArgumentException("Initial scene must be valid.", nameof(initialScene));
            }

            _isReleased = () => !initialScene.IsValid() || !initialScene.isLoaded;
            _validateRelease = () => ValidateRelease(initialScene);
            _unload = () => UnloadAsync(initialScene);
        }

        internal UnityInitialSceneReleaseService(Func<bool> isReleased, Action validateRelease, Func<UniTask> unload)
        {
            _isReleased = isReleased ?? throw new ArgumentNullException(nameof(isReleased));
            _validateRelease = validateRelease ?? throw new ArgumentNullException(nameof(validateRelease));
            _unload = unload ?? throw new ArgumentNullException(nameof(unload));
        }

        public UniTask ReleaseAsync(CancellationToken cancellationToken = default)
        {
            if (_releaseCompletion != null)
            {
                return _releaseCompletion.Task;
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (IsReleased)
            {
                return UniTask.CompletedTask;
            }

            _validateRelease();
            cancellationToken.ThrowIfCancellationRequested();

            // Publish before invoking the external unload API, including synchronous reentrancy.
            UniTaskCompletionSource completion = new UniTaskCompletionSource();
            _releaseCompletion = completion;
            CompleteReleaseAsync(completion).Forget();
            return completion.Task;
        }

        private async UniTask CompleteReleaseAsync(UniTaskCompletionSource completion)
        {
            try
            {
                await _unload();
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
                return;
            }

            completion.TrySetResult();
        }

        private static void ValidateRelease(UnityScene initialScene)
        {
            if (SceneManager.GetActiveScene() == initialScene)
            {
                throw new InvalidOperationException($"Initial scene '{initialScene.name}' cannot be released while it is still the active scene.");
            }

            if (SceneManager.sceneCount <= 1)
            {
                throw new InvalidOperationException($"Initial scene '{initialScene.name}' cannot be released before another scene is loaded.");
            }
        }

        private static async UniTask UnloadAsync(UnityScene initialScene)
        {
            AsyncOperation operation = SceneManager.UnloadSceneAsync(initialScene);
            if (operation == null)
            {
                throw new InvalidOperationException($"Unity did not create an unload operation for initial scene '{initialScene.name}'.");
            }

            await operation.ToUniTask(cancellationToken: CancellationToken.None);
        }
    }
}
