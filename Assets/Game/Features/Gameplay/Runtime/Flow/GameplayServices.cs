using System;

namespace Game.Gameplay
{
    /// <summary>
    /// The services a mode can resolve from its session: the ones the gameplay route was built with, then the
    /// application's. Immutable; safe from any thread.
    /// </summary>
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
                if (service != null && serviceType.IsInstanceOfType(service))
                {
                    return service;
                }
            }

            return _application?.GetService(serviceType);
        }
    }
}
