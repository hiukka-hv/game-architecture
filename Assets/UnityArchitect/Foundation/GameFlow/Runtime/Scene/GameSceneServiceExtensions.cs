using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Scene;

namespace UnityArchitect.GameFlow.Scene
{
    public static class GameSceneServiceExtensions
    {
        public static bool IsLoaded(
            this ISceneService sceneService,
            GameScene scene)
        {
            return RequireService(sceneService)
                .IsLoaded(RequireScene(scene).Id);
        }

        public static bool IsInitialized(
            this ISceneService sceneService,
            GameScene scene)
        {
            return RequireService(sceneService)
                .IsInitialized(RequireScene(scene).Id);
        }

        public static Task LoadAsync(
            this ISceneService sceneService,
            GameScene scene,
            bool activateOnLoad = false,
            bool setAsActiveScene = false,
            CancellationToken cancellationToken = default)
        {
            return LoadAsync(
                sceneService,
                scene,
                activateOnLoad,
                setAsActiveScene,
                null,
                cancellationToken);
        }

        public static Task LoadAsync(
            this ISceneService sceneService,
            GameScene scene,
            bool activateOnLoad,
            bool setAsActiveScene,
            IProgress<float> progress,
            CancellationToken cancellationToken = default)
        {
            RequireService(sceneService);
            RequireScene(scene);

            SceneRequestBuilder builder =
                new SceneRequestBuilder(scene.Id);

            if (activateOnLoad)
            {
                builder.ActivateOnLoad();
            }

            if (setAsActiveScene)
            {
                builder.SetActiveScene();
            }

            if (progress != null)
            {
                builder.WithProgress(progress);
            }

            return sceneService.LoadAsync(
                builder.Build(),
                cancellationToken);
        }

        public static Task PrepareAsync(
            this ISceneService sceneService,
            GameScene scene,
            bool setAsActiveScene,
            CancellationToken cancellationToken = default)
        {
            return RequireService(sceneService)
                .PrepareAsync(
                    RequireScene(scene).Id,
                    setAsActiveScene,
                    cancellationToken);
        }

        public static Task UnloadAsync(
            this ISceneService sceneService,
            GameScene scene,
            CancellationToken cancellationToken = default)
        {
            return RequireService(sceneService)
                .UnloadAsync(
                    RequireScene(scene).Id,
                cancellationToken);
        }

        public static Task SetAsActiveSceneAsync(
            this ISceneService sceneService,
            GameScene scene,
            CancellationToken cancellationToken = default)
        {
            return RequireService(sceneService)
                .SetAsActiveSceneAsync(
                    RequireScene(scene).Id,
                    cancellationToken);
        }

        private static ISceneService RequireService(
            ISceneService sceneService)
        {
            return sceneService
                ?? throw new ArgumentNullException(nameof(sceneService));
        }

        private static GameScene RequireScene(
            GameScene scene)
        {
            if (scene == null)
            {
                throw new ArgumentNullException(nameof(scene));
            }

            return scene;
        }
    }
}
