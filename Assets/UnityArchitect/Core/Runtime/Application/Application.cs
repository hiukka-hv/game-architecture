using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Core.Application
{
    internal sealed class Application : IApplication
    {
        private readonly IServiceResolver _serviceResolver;
        private readonly object _shutdownLock = new object();

        private Task _shutdownTask;

        public IServiceProvider Services { get; }

        internal Application(
            IServiceResolver serviceResolver)
        {
            _serviceResolver = serviceResolver
                ?? throw new ArgumentNullException(
                    nameof(serviceResolver));

            Services = serviceResolver;
        }

        public Task ShutdownAsync(
            CancellationToken cancellationToken = default)
        {
            lock (_shutdownLock)
            {
                if (_shutdownTask == null)
                {
                    _shutdownTask =
                        ShutdownHandlersAsync(cancellationToken);
                }

                return _shutdownTask;
            }
        }

        private async Task ShutdownHandlersAsync(
            CancellationToken cancellationToken)
        {
            IReadOnlyList<IApplicationShutdownHandler> handlers =
                Services.GetServices<IApplicationShutdownHandler>();

            List<Exception> exceptions = null;

            for (int index = handlers.Count - 1;
                 index >= 0;
                 index--)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    await handlers[index]
                        .ShutdownAsync(cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    if (exceptions == null)
                    {
                        exceptions = new List<Exception>();
                    }

                    exceptions.Add(exception);
                }
            }

            if (exceptions != null)
            {
                throw new AggregateException(
                    "One or more application services failed during shutdown.",
                    exceptions);
            }
        }

        public void Dispose()
        {
            _serviceResolver.Dispose();
        }
    }
}
