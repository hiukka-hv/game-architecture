using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;

namespace UnityArchitect.Platforms.Unity.Scene
{
    /// <summary>
    /// Registers services in the scope of its scene.
    /// </summary>
    public abstract class UnitySceneServiceInstaller :
        MonoBehaviour,
        IModule
    {
        private static readonly IReadOnlyList<Type> EmptyDependencies =
            Array.Empty<Type>();

        public virtual IReadOnlyList<Type> Dependencies =>
            EmptyDependencies;

        internal void Install(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            if (!isActiveAndEnabled)
            {
                throw new InvalidOperationException(
                    $"Scene service installer '{GetType().FullName}' " +
                    "must be active and enabled.");
            }

            ValidateConfiguration();
            ConfigureServices(services);
        }

        void IModule.ConfigureServices(ServiceCollection services)
        {
            Install(services);
        }

        internal void Prepare(IServiceProvider parentProvider)
        {
            PrepareConfiguration(parentProvider);
        }

        /// <summary>
        /// Runs before validation with the services of the parent scope, so an installer can use a configuration that
        /// the application supplies in place of its own serialized one.
        /// </summary>
        protected virtual void PrepareConfiguration(IServiceProvider parentProvider)
        {
        }

        protected virtual void ValidateConfiguration()
        {
        }

        protected abstract void ConfigureServices(ServiceCollection services);

        protected static T Require<T>(T value, string fieldName)
            where T : UnityEngine.Object
        {
            if (value == null)
            {
                throw new InvalidOperationException(
                    $"Required scene service reference '{fieldName}' is missing.");
            }

            return value;
        }
    }
}
