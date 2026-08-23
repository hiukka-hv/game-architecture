using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    internal sealed class UnityUINavigationSceneLifetime :
        ISceneServiceLifetime
    {
        private readonly IServiceProvider _serviceProvider;
        private bool _initialized;

        public UnityUINavigationSceneLifetime(
            IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider
                ?? throw new ArgumentNullException(nameof(serviceProvider));
        }

        public UniTask InitializeAsync(
            CancellationToken cancellationToken = default)
        {
            if (_initialized)
            {
                return UniTask.CompletedTask;
            }

            cancellationToken.ThrowIfCancellationRequested();
            UINavigationService service =
                _serviceProvider.GetRequiredService<
                    UINavigationService>();
            service.Initialize();
            cancellationToken.ThrowIfCancellationRequested();
            _initialized = true;
            return UniTask.CompletedTask;
        }

        public UniTask ShutdownAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _initialized = false;
            return UniTask.CompletedTask;
        }
    }
}
