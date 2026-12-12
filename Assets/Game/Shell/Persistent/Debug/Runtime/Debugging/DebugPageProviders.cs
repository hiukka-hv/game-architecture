using System;
using UnityArchitect.Core.DependencyInjection;

namespace Game.Debugging
{
    internal sealed class DebugServiceAccessor
    {
        private readonly IServiceProvider _applicationServices;
        private readonly ISharedServiceProvider _sharedServices;

        public DebugServiceAccessor(
            IServiceProvider applicationServices,
            ISharedServiceProvider sharedServices)
        {
            _applicationServices = applicationServices
                ?? throw new ArgumentNullException(
                    nameof(applicationServices));
            _sharedServices = sharedServices
                ?? throw new ArgumentNullException(
                    nameof(sharedServices));
        }

        public TService GetApplication<TService>()
            where TService : class
        {
            return Get<TService>(
                _applicationServices,
                "application");
        }

        public TService TryGetApplication<TService>()
            where TService : class
        {
            return GetOrNull<TService>(_applicationServices);
        }

        public TService GetShared<TService>()
            where TService : class
        {
            return Get<TService>(
                _sharedServices,
                "shared");
        }

        public TService TryGetShared<TService>()
            where TService : class
        {
            return GetOrNull<TService>(_sharedServices);
        }

        private static TService Get<TService>(
            IServiceProvider services,
            string scopeName)
            where TService : class
        {
            return GetOrNull<TService>(services)
                   ?? throw new InvalidOperationException(
                       $"Diagnostics service '{typeof(TService).Name}' " +
                       $"is not available in the {scopeName} scope.");
        }

        private static TService GetOrNull<TService>(
            IServiceProvider services)
            where TService : class
        {
            return services.GetService(typeof(TService)) as TService;
        }
    }
}
