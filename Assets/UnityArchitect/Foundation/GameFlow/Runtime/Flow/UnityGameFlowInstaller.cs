using System;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;

namespace UnityArchitect.GameFlow
{
    [AddComponentMenu("Unity Architect/Game Flow/Game Flow Installer")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(GameFlowRunner))]
    public sealed class UnityGameFlowInstaller :
        UnityApplicationInstaller
    {
        [SerializeField]
        private GameFlowPipelineConfig pipelineConfig;

        public override void Install(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            if (builder == null)
            {
                throw new ArgumentNullException(nameof(builder));
            }

            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (pipelineConfig == null)
            {
                throw new InvalidOperationException(
                    "Assign a GameFlowPipelineConfig to the Game Flow " +
                    "installer.");
            }

            pipelineConfig.Validate();
            builder.Services.AddSingleton(pipelineConfig);
            builder.Modules.Add(new GameFlowModule());
        }
    }
}
