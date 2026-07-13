using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Resource
{
    public static class UnityResourceServiceExtensions
    {
        public static Task<GameObject> InstantiateAsync(
            this IUnityResourceService resourceService,
            string key,
            CancellationToken cancellationToken = default)
        {
            if (resourceService == null)
            {
                throw new ArgumentNullException(nameof(resourceService));
            }

            return resourceService.InstantiateAsync(
                key,
                null,
                false,
                cancellationToken);
        }

        public static Task<GameObject> InstantiateAsync(
            this IUnityResourceService resourceService,
            string key,
            Transform parent,
            CancellationToken cancellationToken = default)
        {
            if (resourceService == null)
            {
                throw new ArgumentNullException(nameof(resourceService));
            }

            return resourceService.InstantiateAsync(
                key,
                parent,
                false,
                cancellationToken);
        }

        public static void ReleaseInstance(
            this IUnityResourceService resourceService,
            Component component)
        {
            if (resourceService == null)
            {
                throw new ArgumentNullException(nameof(resourceService));
            }

            if (component == null)
            {
                return;
            }

            resourceService.ReleaseInstance(
                component.gameObject);
        }
    }
}