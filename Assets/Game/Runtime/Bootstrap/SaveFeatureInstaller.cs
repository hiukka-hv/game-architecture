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
        private string saveDirectoryName = "Saves";

        protected override void ValidateFeature()
        {
            if (string.IsNullOrWhiteSpace(saveDirectoryName))
            {
                throw new InvalidOperationException(
                    "Save directory name is not configured.");
            }
        }

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            builder.Modules.Add(new SaveModule());
            builder.Modules.Add(
                new UnitySaveModule(saveDirectoryName));
        }
    }
}
