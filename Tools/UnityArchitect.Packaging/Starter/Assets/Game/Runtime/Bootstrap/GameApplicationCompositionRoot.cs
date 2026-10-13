using System;
using Game.Configuration;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.GameFlow;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Logging;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Scene;

namespace Game.Bootstrap
{
    public sealed class GameApplicationCompositionRoot : UnityApplicationInstaller
    {
        [SerializeField]
        private GameRuntimeConfig runtimeConfig;

        [SerializeField]
        private SceneCatalog sceneCatalog;

        [SerializeField]
        private GameFlowPipelineConfig pipeline;

        [SerializeField]
        private UnityTransitionSetup transition;

        public override void Install(ApplicationBuilder builder, UnityApplicationContext context)
        {
            if (runtimeConfig == null || sceneCatalog == null || pipeline == null || transition == null)
            {
                throw new InvalidOperationException("Complete the Foundation starter composition references.");
            }

            pipeline.Validate();
            sceneCatalog.Validate();
            builder.Services.AddSingleton(runtimeConfig.CreateOptions());
            builder.Services.AddSingleton(pipeline);
            builder.Modules.Add(new UnityLoggingModule(runtimeConfig.LogConfig));
            builder.Modules.Add(new SceneModule(sceneCatalog.CreateRegistry()));
            builder.Modules.Add(new UnitySceneModule());
            transition.Configure(builder, context.Root);
            builder.Modules.Add(new GameFlowModule());
        }
    }
}
