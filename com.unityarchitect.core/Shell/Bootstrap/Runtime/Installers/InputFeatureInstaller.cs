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

        private GameFeatureContent _content = GameFeatureContent.Empty;

        internal override void Extend(GameFeatureContent content)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
        }

        protected override void ValidateFeature()
        {
            Require(inputActions, nameof(inputActions));
        }

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            builder.Modules.Add(new InputModule());
            builder.Modules.Add(new UnityInputModule(Combine(inputActions, _content.InputActions)));
        }

        // Maps travel as JSON so their ids survive; saved binding overrides refer to those ids.
        private static InputActionAsset Combine(InputActionAsset shell, IReadOnlyList<InputActionAsset> additions)
        {
            if (additions.Count == 0)
            {
                return shell;
            }

            InputActionAsset combined = Instantiate(shell);
            combined.name = shell.name;
            combined.hideFlags = HideFlags.DontSave;
            foreach (InputActionAsset addition in additions)
            {
                foreach (InputActionMap map in InputActionMap.FromJson(InputActionMap.ToJson(addition.actionMaps)))
                {
                    combined.AddActionMap(map);
                }
            }

            return combined;
        }
    }
}
