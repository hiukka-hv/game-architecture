using System;
using System.Text;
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
            return new DebugPageBuilder(Id, DisplayName)
                .Value("Unity active scene", () => SceneManager.GetActiveScene().name)
                .Value("Service", () => _services.GetApplication<ISceneService>().GetType().Name)
                .Control(new DebugTextArea("Loaded scenes / lifecycle / source", DescribeScenes))
                .Build();
        }

        private string DescribeScenes()
        {
            ISceneService service = _services.GetApplication<ISceneService>();
            StringBuilder result = new StringBuilder();
            foreach (GameScene scene in _catalog.Scenes)
            {
                if (!service.IsLoaded(scene.Id))
                {
                    continue;
                }
                result.AppendLine(scene.Id + (scene.Persistent ? " [Persistent]" : ""));
                result.AppendLine($"Activated: {service.IsContentActivated(scene.Id)} / " +
                    $"Initialized: {service.IsInitialized(scene.Id)} / Entered: {service.IsEntered(scene.Id)}");
                result.AppendLine(scene.Address);
                result.AppendLine();
            }
            return result.Length == 0 ? "No catalog scenes loaded." : result.ToString();
        }
    }
}
