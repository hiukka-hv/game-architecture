using System;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.GameFlow
{
    public sealed class GameFlowContext
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ISharedServiceProvider _sharedServices;
        private readonly Action<float, string> _reportProgress;

        public GameFlowContext(IServiceProvider serviceProvider) : this(serviceProvider, null, null)
        {
        }

        public GameFlowContext(IServiceProvider serviceProvider, ISharedServiceProvider sharedServices)
            : this(serviceProvider, sharedServices, null)
        {
        }

        private GameFlowContext(
            IServiceProvider serviceProvider,
            ISharedServiceProvider sharedServices,
            Action<float, string> reportProgress)
        {
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
            _sharedServices = sharedServices;
            _reportProgress = reportProgress;
        }

        /// <summary>Reports progress for the active attempt; valid reports after its reporting boundary are ignored.</summary>
        /// <remarks>Retained cleanup may still use services, but cannot update a closed attempt's progress.</remarks>
        public void ReportProgress(float progress, string message = null)
        {
            if (!float.IsFinite(progress) || progress < 0f || progress > 1f)
            {
                throw new ArgumentOutOfRangeException(nameof(progress), "Progress must be finite and between zero and one.");
            }

            _reportProgress?.Invoke(progress, message);
        }

        internal GameFlowContext WithProgressReporter(Action<float, string> reportProgress)
        {
            return new GameFlowContext(_serviceProvider, _sharedServices, reportProgress);
        }

        /// <summary>Resolves an optional service; null when none is registered.</summary>
        public TService GetService<TService>()
            where TService : class
        {
            return _serviceProvider.GetService(typeof(TService)) as TService;
        }

        public TService GetRequiredService<TService>()
            where TService : class
        {
            return _serviceProvider.GetRequiredService<TService>();
        }

        public TService GetRequiredSharedService<TService>()
            where TService : class
        {
            if (_sharedServices == null)
            {
                throw new InvalidOperationException("The shared service scope is not available.");
            }

            return _sharedServices.GetRequiredService<TService>();
        }
    }
}
