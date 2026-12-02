using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Systems.Input;

namespace UnityArchitect.Platforms.Unity.Input
{
    /// <summary>Registers the Unity input source and its services.</summary>
    public sealed class UnityInputModule :
        IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[]
            {
                typeof(InputModule)
            };

        private readonly InputActionAsset _inputActions;

        public IReadOnlyList<Type> Dependencies =>
            ModuleDependencies;

        public UnityInputModule(
            InputActionAsset inputActions)
        {
            _inputActions = inputActions
                ?? throw new ArgumentNullException(nameof(inputActions));
        }

        public void ConfigureServices(
            ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddSingleton<UnityInputSource>(
                serviceProvider =>
                    new UnityInputSource(
                        _inputActions));

            services.AddSingleton<IInputSource>(
                serviceProvider =>
                    serviceProvider
                        .GetRequiredService<UnityInputSource>());
        }
    }
}
