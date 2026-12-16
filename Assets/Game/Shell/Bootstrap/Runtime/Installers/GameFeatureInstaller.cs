using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Platforms.Unity.Bootstrap;

namespace Game.Bootstrap
{
    public abstract class GameFeatureInstaller :
        MonoBehaviour
    {
        private static readonly IReadOnlyList<Type> NoInstallDependencies =
            Array.Empty<Type>();

        public virtual IReadOnlyList<Type> InstallAfter =>
            NoInstallDependencies;

        /// <summary>Receives what feature sets add, before installation. Only shell installers consume it.</summary>
        internal virtual void Extend(GameFeatureContent content)
        {
        }

        internal void Prepare(GameFeatureContent content)
        {
            PrepareConfiguration(content.ConfigOverrides);
            Extend(content);
        }

        /// <summary>
        /// Runs before validation. Override it to use a config a feature set supplies in place of a serialized one.
        /// Installers run on the prefab asset, so keep the result in a non-serialized field.
        /// </summary>
        protected virtual void PrepareConfiguration(GameConfigOverrides overrides)
        {
        }

        internal void Install(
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

            ValidateFeature();
            InstallFeature(builder, context);
        }

        /// <summary>
        /// Runs after every installer has installed, only for installers of a Game-layer feature set. Override it to
        /// put the game's own logic in place of a core or template service, with <c>ReplaceSingleton</c>.
        /// </summary>
        protected virtual void ReplaceServices(ApplicationBuilder builder, UnityApplicationContext context)
        {
        }

        internal void Replace(ApplicationBuilder builder, UnityApplicationContext context, bool isGameInstaller)
        {
            if (isGameInstaller)
            {
                ReplaceServices(builder, context);
                return;
            }

            System.Reflection.MethodInfo method = GetType().GetMethod(nameof(ReplaceServices),
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (method != null && method.DeclaringType != typeof(GameFeatureInstaller))
            {
                throw new InvalidOperationException(
                    $"Installer '{GetType().FullName}' replaces services but is not part of a Game feature set; " +
                    "only a game may replace core or template services.");
            }
        }

        protected virtual void ValidateFeature()
        {
        }

        protected abstract void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context);

        protected static T Require<T>(
            T reference,
            string fieldName)
            where T : UnityEngine.Object
        {
            if (reference == null)
            {
                throw new InvalidOperationException(
                    $"Feature reference '{fieldName}' is not assigned.");
            }

            return reference;
        }
    }
}
