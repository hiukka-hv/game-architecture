using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.GameFlow
{
    public sealed class GameFlowContext
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ISharedServiceProvider _sharedServices;

        public GameFlowContext(
            IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider
                ?? throw new ArgumentNullException(
                    nameof(serviceProvider));

            _sharedServices =
                serviceProvider.GetService<
                    ISharedServiceProvider>();
        }

        public TService GetRequiredService<TService>()
            where TService : class
        {
            TService sharedService =
                _sharedServices?.GetService(
                    typeof(TService)) as TService;

            return sharedService ??
                   _serviceProvider
                       .GetRequiredService<TService>();
        }
    }

    public abstract class GameFlowStep :
        ScriptableObject
    {
        public virtual void Validate()
        {
        }

        public abstract UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default);

        protected TReference Require<TReference>(
            TReference reference,
            string fieldName)
            where TReference : UnityEngine.Object
        {
            if (reference == null)
            {
                throw new InvalidOperationException(
                    $"Game flow step '{name}' requires '{fieldName}'.");
            }

            return reference;
        }
    }
}
