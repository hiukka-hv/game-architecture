using System;
using System.Collections.Generic;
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
        private static readonly IReadOnlyList<Type> InstallationDependencies =
            new[]
            {
                typeof(CoreInfrastructureFeatureInstaller)
            };

        public override IReadOnlyList<Type> InstallAfter =>
            InstallationDependencies;

        [UnityEngine.SerializeField]
        private SceneCatalog sceneCatalog;

        private GameFeatureContent _content = GameFeatureContent.Empty;

        internal override void Extend(GameFeatureContent content)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
        }

        protected override void ValidateFeature()
        {
            Require(sceneCatalog, nameof(sceneCatalog))
                .Validate();
        }

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            SceneCatalog catalog = _content.Scenes.Count == 0
                ? sceneCatalog
                : sceneCatalog.CreateExtended(_content.Scenes);
            builder.Services.AddSingleton(catalog);

            builder.Modules.Add(
                new SceneModule(
                    catalog.CreateRegistry()));

            builder.Modules.Add(
                new UnitySceneModule());
        }
    }
}
