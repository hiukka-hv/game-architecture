using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Scene;

namespace Game.Bootstrap
{
    [UnityEngine.AddComponentMenu("Unity Architect/Features/Scene")]
    [UnityEngine.DisallowMultipleComponent]
    public sealed class SceneFeatureInstaller :
        GameFeatureInstaller
    {
        [UnityEngine.SerializeField]
        private SceneCatalog sceneCatalog;

        protected override void ValidateFeature()
        {
            Require(sceneCatalog, nameof(sceneCatalog))
                .Validate();
        }

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            builder.Services.AddSingleton(
                sceneCatalog.CreateGameSceneMap());

            builder.Modules.Add(
                new SceneModule(
                    sceneCatalog.CreateRegistry()));

            builder.Modules.Add(
                new UnitySceneModule());
        }
    }
}
