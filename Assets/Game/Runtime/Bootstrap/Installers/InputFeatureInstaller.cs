using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityArchitect.Core.Application;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Input;
using UnityArchitect.Systems.Input;

namespace Game.Bootstrap
{
    [AddComponentMenu("Unity Architect/Features/Input")]
    [DisallowMultipleComponent]
    public sealed class InputFeatureInstaller : GameFeatureInstaller
    {
        private static readonly IReadOnlyList<Type> InstallationDependencies =
            new[]
            {
                typeof(CoreInfrastructureFeatureInstaller)
            };

        public override IReadOnlyList<Type> InstallAfter =>
            InstallationDependencies;

        [SerializeField]
        private InputActionAsset inputActions;

        protected override void ValidateFeature()
        {
            Require(inputActions, nameof(inputActions));
        }

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            builder.Modules.Add(new InputModule());
            builder.Modules.Add(new UnityInputModule(inputActions));
        }
    }
}
