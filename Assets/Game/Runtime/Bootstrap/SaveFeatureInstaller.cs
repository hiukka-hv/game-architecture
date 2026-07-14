using System;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Save;
using UnityArchitect.Systems.Save;

namespace Game.Bootstrap
{
    [AddComponentMenu("Unity Architect/Features/Save")]
    [DisallowMultipleComponent]
    public sealed class SaveFeatureInstaller :
        GameFeatureInstaller
    {
        [SerializeField]
        private SaveConfig saveConfig;

        protected override void ValidateFeature()
        {
            if (saveConfig == null)
            {
                throw new InvalidOperationException(
                    "Save config is not assigned.");
            }
        }

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            builder.Modules.Add(new SaveModule());
            builder.Modules.Add(
                new UnitySaveModule(saveConfig));
        }
    }
}
