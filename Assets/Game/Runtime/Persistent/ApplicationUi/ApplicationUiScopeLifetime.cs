using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Presentation;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Persistent.ApplicationUi
{
    internal sealed class ApplicationUiScopeLifetime :
        ISceneServiceLifetime
    {
        private readonly UnityUIScope _scope;
        private readonly IServiceProvider _serviceProvider;

        private bool _ownsScope;
        private bool _initialized;

        public ApplicationUiScopeLifetime(
            UnityUIScope scope,
            IServiceProvider serviceProvider)
        {
            _scope = scope
                ?? throw new ArgumentNullException(nameof(scope));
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
            _ownsScope = true;

            try
            {
                _scope.Initialize(_serviceProvider);
                cancellationToken.ThrowIfCancellationRequested();
                _scope.Enter();
                cancellationToken.ThrowIfCancellationRequested();
                _initialized = true;
            }
            catch (Exception initializationException)
            {
                _ownsScope = false;
                _initialized = false;

                try
                {
                    _scope.Dispose();
                }
                catch (Exception cleanupException)
                {
                    throw new AggregateException(
                        "Application UI scope failed during initialization " +
                        "and cleanup.",
                        initializationException,
                        cleanupException);
                }

                throw;
            }

            return UniTask.CompletedTask;
        }

        public UniTask ShutdownAsync(
            CancellationToken cancellationToken = default)
        {
            if (!_ownsScope)
            {
                return UniTask.CompletedTask;
            }

            List<Exception> exceptions = null;

            try
            {
                _scope.Exit();
            }
            catch (Exception exception)
            {
                AddException(ref exceptions, exception);
            }

            try
            {
                _scope.Dispose();
            }
            catch (Exception exception)
            {
                AddException(ref exceptions, exception);
            }

            _ownsScope = false;
            _initialized = false;

            if (exceptions != null)
            {
                throw new AggregateException(
                    "Application UI scope failed during shutdown.",
                    exceptions);
            }

            return UniTask.CompletedTask;
        }

        private static void AddException(
            ref List<Exception> exceptions,
            Exception exception)
        {
            if (exceptions == null)
            {
                exceptions = new List<Exception>();
            }

            exceptions.Add(exception);
        }
    }
}
