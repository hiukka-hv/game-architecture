using System;
using UnityArchitect.Core.DependencyInjection;

namespace Game.Debugging
{
    internal sealed class DebugServiceAccessor
    {
        private readonly IServiceProvider _services;
        private readonly ISharedServiceProvider _sharedServices;

        public DebugServiceAccessor(IServiceProvider services)
        {
            _services = services
                ?? throw new ArgumentNullException(nameof(services));
            _sharedServices =
                services.GetService<ISharedServiceProvider>();
        }

        public TService Get<TService>() where TService : class
        {
            return TryGet<TService>()
                   ?? throw new InvalidOperationException(
                       $"Service '{typeof(TService).Name}' is not available.");
        }

        public TService TryGet<TService>() where TService : class
        {
            return _sharedServices?.GetService(typeof(TService)) as TService
                   ?? _services.GetService<TService>();
        }
    }
}
