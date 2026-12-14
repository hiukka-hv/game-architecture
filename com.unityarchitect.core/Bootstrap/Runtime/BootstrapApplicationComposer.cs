using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Platforms.Unity.Bootstrap
{
    internal static class BootstrapApplicationComposer
    {
        internal static IApplication Create(
            GameObject host,
            Transform applicationRoot,
            IUnityApplicationLifetime lifetime,
            UnityApplicationInstaller[] installers,
            bool isValidation = false)
        {
            if (installers == null)
            {
                throw new ArgumentNullException(nameof(installers));
            }

            Transform root = applicationRoot != null ? applicationRoot : host.transform;
            UnityApplicationContext context = new UnityApplicationContext(host, root, isValidation);
            ApplicationBuilder builder = new ApplicationBuilder();

            builder.Services.AddSingleton(context);
            IInitialSceneReleaseService sceneRelease = new UnityInitialSceneReleaseService(host.scene);
            builder.Services.AddSingleton<IUnityApplicationLifetime>(isValidation ? new ValidationApplicationLifetime() : lifetime);
            builder.Services.AddSingleton<IInitialSceneReleaseService>(
                isValidation ? new ValidationInitialSceneReleaseService(sceneRelease) : sceneRelease);

            foreach (UnityApplicationInstaller installer in installers)
            {
                installer.Install(builder, context);
            }

            IApplication application = null;
            try
            {
                application = builder.Build();
                ValidateApplicationComposition(application.Services);
                return application;
            }
            catch (Exception creationException)
            {
                if (application != null)
                {
                    try
                    {
                        application.Dispose();
                    }
                    catch (Exception cleanupException)
                    {
                        throw new AggregateException(
                            "Unity application failed during composition and cleanup.",
                            creationException,
                            cleanupException);
                    }
                }

                throw;
            }
        }

        private sealed class ValidationApplicationLifetime : IUnityApplicationLifetime
        {
            public UniTask WaitForStartupAsync(CancellationToken cancellationToken = default)
            {
                throw new InvalidOperationException("Application startup cannot be awaited during composition validation.");
            }

            public UniTask ShutdownAsync(CancellationToken cancellationToken = default)
            {
                throw new InvalidOperationException("Application shutdown cannot be requested during composition validation.");
            }
        }

        private sealed class ValidationInitialSceneReleaseService : IInitialSceneReleaseService
        {
            private readonly IInitialSceneReleaseService _sceneRelease;

            public ValidationInitialSceneReleaseService(IInitialSceneReleaseService sceneRelease)
            {
                _sceneRelease = sceneRelease;
            }

            public bool IsReleased => _sceneRelease.IsReleased;

            public UniTask ReleaseAsync(CancellationToken cancellationToken = default)
            {
                throw new InvalidOperationException("Initial scene release is not allowed during composition validation.");
            }
        }

        private static void ValidateApplicationComposition(IServiceProvider serviceProvider)
        {
            IReadOnlyList<IApplicationCompositionValidator> validators = serviceProvider.GetServices<IApplicationCompositionValidator>();
            for (int index = 0; index < validators.Count; index++)
            {
                validators[index].Validate();
            }
        }
    }
}
