using Game.Flow;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Platforms.Unity.Bootstrap;

namespace Game.Bootstrap
{
    [AddComponentMenu("Unity Architect/Features/Game Flow")]
    [DisallowMultipleComponent]
    public sealed class GameFlowFeatureInstaller :
        GameFeatureInstaller
    {
        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            builder.Modules.Add(
                new GameFlowModule());
        }
    }
}
