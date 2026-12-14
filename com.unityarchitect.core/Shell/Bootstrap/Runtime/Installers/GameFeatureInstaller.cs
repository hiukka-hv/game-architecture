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
