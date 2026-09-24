using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Bootstrap;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.GameFlow.Scene;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Scene;

namespace Game.Debugging
{
    internal sealed class SceneDebugPageProvider : IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;
        private readonly SceneCatalog _catalog;
        private int _selectedSceneIndex;

        public string Id => "scene";
        public string DisplayName => "Scenes";
        public int Order => 10;

        public SceneDebugPageProvider(
            DebugServiceAccessor services,
            SceneCatalog catalog)
        {
            _services = services
                ?? throw new ArgumentNullException(nameof(services));
            _catalog = catalog
                ?? throw new ArgumentNullException(nameof(catalog));
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("Selected Scene")
                .Value("Scene", GetSelectedSceneLabel)
                .Value("Address", () => SelectedScene().Address)
                .Value("Lifetime", GetSelectedSceneLifetime)
                .Button("Previous Scene", SelectPreviousSceneAsync)
                .Button("Next Scene", SelectNextSceneAsync)
                .Header("Runtime State")
                .Value("Loaded", GetSelectedSceneLoaded)
                .Value("Content Activated", GetSelectedSceneContentActivated)
                .Value("Initialized", GetSelectedSceneInitialized)
                .Value("Entered", GetSelectedSceneEntered)
                .Button("Load Selected", LoadSelectedSceneAsync)
                .Button("Prepare Selected", PrepareSelectedSceneAsync)
                .Button("Set Selected Active", SetSelectedSceneActiveAsync)
                .Button("Unload Selected", UnloadSelectedSceneAsync, true)
                .Build();
        }

        private GameScene SelectedScene()
        {
            if (_catalog.Scenes.Count == 0)
            {
                throw new InvalidOperationException(
                    "Scene catalog contains no scenes.");
            }

            if (_selectedSceneIndex < 0 ||
                _selectedSceneIndex >= _catalog.Scenes.Count)
            {
                _selectedSceneIndex = 0;
            }

            return _catalog.Scenes[_selectedSceneIndex];
        }

        private string GetSelectedSceneLabel()
        {
            GameScene scene = SelectedScene();
            return $"{_selectedSceneIndex + 1} / {_catalog.Scenes.Count}: " +
                   scene.Id;
        }

        private string GetSelectedSceneLifetime()
        {
            return SelectedScene().Persistent
                ? "Persistent"
                : "Transient";
        }

        private string GetSelectedSceneLoaded()
        {
            GameScene scene = SelectedScene();
            return SceneService().IsLoaded(scene.Id).ToString();
        }

        private string GetSelectedSceneContentActivated()
        {
            GameScene scene = SelectedScene();
            return SceneService().IsContentActivated(scene.Id).ToString();
        }

        private string GetSelectedSceneInitialized()
        {
            GameScene scene = SelectedScene();
            return SceneService().IsInitialized(scene.Id).ToString();
        }

        private string GetSelectedSceneEntered()
        {
            GameScene scene = SelectedScene();
            return SceneService().IsEntered(scene.Id).ToString();
        }

        private Task SelectPreviousSceneAsync(
            CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            int count = _catalog.Scenes.Count;
            _selectedSceneIndex =
                (_selectedSceneIndex + count - 1) % count;
            return Task.CompletedTask;
        }

        private Task SelectNextSceneAsync(
            CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            _selectedSceneIndex =
                (_selectedSceneIndex + 1) % _catalog.Scenes.Count;
            return Task.CompletedTask;
        }

        private Task LoadSelectedSceneAsync(
            CancellationToken token)
        {
            return SceneService().LoadAsync(
                SelectedScene(),
                cancellationToken: token);
        }

        private Task PrepareSelectedSceneAsync(
            CancellationToken token)
        {
            return SceneService().PrepareAsync(
                SelectedScene(),
                false,
                token);
        }

        private Task SetSelectedSceneActiveAsync(
            CancellationToken token)
        {
            return SceneService().SetAsActiveSceneAsync(
                SelectedScene(),
                token);
        }

        private Task UnloadSelectedSceneAsync(
            CancellationToken token)
        {
            GameScene scene = SelectedScene();
            if (scene.Persistent)
            {
                throw new InvalidOperationException(
                    $"Persistent scene '{scene.Id}' cannot be unloaded " +
                    "during normal application flow.");
            }

            return SceneService().UnloadAsync(
                scene,
                token);
        }

        private ISceneService SceneService()
        {
            return _services.GetApplication<ISceneService>();
        }
    }

}
