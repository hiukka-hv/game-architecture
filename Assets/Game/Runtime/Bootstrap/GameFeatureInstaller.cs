using System;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Platforms.Unity.Bootstrap;

namespace Game.Bootstrap
{
    public abstract class GameFeatureInstaller :
        UnityApplicationInstaller
    {
        public sealed override void Install(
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
