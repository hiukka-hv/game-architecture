using System;
using Game.Bootstrap;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.GameFlow.Scene;
using UnityArchitect.Systems.Scene;

namespace Game.Debugging
{
    internal sealed class SceneDebugPageProvider : IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;
        private readonly SceneCatalog _catalog;

        public string Id => "scene";
        public string DisplayName => "Scenes";
        public int Order => 10;

        public SceneDebugPageProvider(
            IServiceProvider services,
            SceneCatalog catalog)
        {
            _services = new DebugServiceAccessor(services);
            _catalog = catalog
                ?? throw new ArgumentNullException(nameof(catalog));
        }

        public DebugPage CreatePage()
        {
            DebugPageBuilder builder =
                new DebugPageBuilder(Id, DisplayName)
                    .Header("Scene Service");

            for (int index = 0;
                 index < _catalog.Scenes.Count;
                 index++)
            {
                GameScene scene = _catalog.Scenes[index];
                GameScene capturedScene = scene;

                builder
                    .Header($"{scene.Id} ({(scene.Persistent ? "Persistent" : "Transient")})")
                    .Value("Address", () => capturedScene.Address)
                    .Value("Loaded", () => SceneService().IsLoaded(capturedScene).ToString())
                    .Value("Initialized", () => SceneService().IsInitialized(capturedScene).ToString())
                    .Value("Entered", () => SceneService().IsEntered(capturedScene.Id).ToString())
                    .Button(
                        $"Load {scene.Id}",
                        token => SceneService().LoadAsync(
                            capturedScene,
                            cancellationToken: token))
                    .Button(
                        $"Prepare {scene.Id}",
                        token => SceneService().PrepareAsync(
                            capturedScene,
                            false,
                            token))
                    .Button(
                        $"Set {scene.Id} Active",
                        token => SceneService().SetAsActiveSceneAsync(
                            capturedScene,
                            token));

                if (!scene.Persistent)
                {
                    builder.Button(
                        $"Unload {scene.Id}",
                        token => SceneService().UnloadAsync(
                            capturedScene,
                            token),
                        true);
                }
            }

            return builder.Build();
        }

        private ISceneService SceneService()
        {
            return _services.Get<ISceneService>();
        }
    }

}
