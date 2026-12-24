using System;
using UnityArchitect.Core.DependencyInjection;

namespace Game.Gameplay
{
    internal sealed class GameplayServices : IServiceProvider
    {
        private readonly IServiceProvider _application;
        private readonly object[] _known;

        public GameplayServices(IServiceProvider application, params object[] known)
        {
            _application = application;
            _known = known;
        }

        public object GetService(Type serviceType)
        {
            foreach (object service in _known)
            {
                if (service is IServiceProvider fallback && !serviceType.IsInstanceOfType(service))
                {
                    object resolved = fallback.GetService(serviceType);
                    if (resolved != null)
                    {
                        return resolved;
                    }
                }
                else if (service != null && serviceType.IsInstanceOfType(service))
                {
                    return service;
                }
            }

            object application = _application?.GetService(serviceType);
            if (application != null || serviceType == typeof(ISharedServiceProvider))
            {
                return application;
            }

            return _application?.GetService(typeof(ISharedServiceProvider)) is ISharedServiceProvider shared
                ? shared.GetService(serviceType)
                : null;
        }
    }
}
