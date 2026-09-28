using System;
using System.Threading.Tasks;
using UnityEngine.SceneManagement;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Scene;

namespace Game.Debugging
{
    internal sealed class SceneDebugPageProvider : IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;
        private readonly SceneCatalog _catalog;
        private bool _showDetails;

        public SceneDebugPageProvider(DebugServiceAccessor services, SceneCatalog catalog)
        {
            _services = services ?? throw new ArgumentNullException(nameof(services));
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        }

        public string Id => "scene";
        public string DisplayName => "Scenes";
        public int Order => 10;

        public DebugPage CreatePage()
        {
            DebugPageBuilder builder = new DebugPageBuilder(Id, DisplayName)
                .Value("Unity active scene", () => SceneManager.GetActiveScene().name)
                .Toggle("Technical details", () => _showDetails, (value, token) =>
                {
                    _showDetails = value;
                    return Task.CompletedTask;
                })
                .Value("Scene service", () => Service.GetType().Name)
                .When(() => _showDetails)
                .Value("Loaded scenes", DescribeCount);
            foreach (GameScene scene in _catalog.Scenes)
            {
                builder.Header(scene.Id + (scene.Persistent ? " · Persistent" : " · Scene"))
                    .When(() => Service.IsLoaded(scene.Id))
                    .Value("State", () => DescribeState(scene))
                    .When(() => Service.IsLoaded(scene.Id))
                    .Value("Activation", () => Service.IsContentActivated(scene.Id) ? "Activated" : "Not activated")
                    .When(() => _showDetails && Service.IsLoaded(scene.Id))
                    .Value("Initialization", () => Service.IsInitialized(scene.Id) ? "Initialized" : "Not initialized")
                    .When(() => _showDetails && Service.IsLoaded(scene.Id))
                    .Value("Entry", () => Service.IsEntered(scene.Id) ? "Entered" : "Not entered")
                    .When(() => _showDetails && Service.IsLoaded(scene.Id))
                    .Value("Source / address", () => scene.Address)
                    .When(() => _showDetails && Service.IsLoaded(scene.Id));
            }
            return builder.Build();
        }

        private ISceneService Service => _services.GetApplication<ISceneService>();

        private string DescribeCount()
        {
            int count = 0;
            ISceneService service = Service;
            foreach (GameScene scene in _catalog.Scenes)
            {
                if (service.IsLoaded(scene.Id))
                {
                    count++;
                }
            }
            return count == 0 ? "No catalog scenes loaded." : count.ToString();
        }

        private string DescribeState(GameScene scene)
        {
            ISceneService service = Service;
            if (service.IsEntered(scene.Id))
            {
                return "Entered";
            }
            if (service.IsInitialized(scene.Id))
            {
                return "Initialized · not entered";
            }
            return service.IsContentActivated(scene.Id)
                ? "Activated · not initialized" : "Loaded · not activated";
        }
    }
}
