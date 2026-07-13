using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;

namespace UnityArchitect.GameFlow
{
    [DisallowMultipleComponent]
    public sealed class GameFlowRunner :
        MonoBehaviour,
        IUnityApplicationConsumer
    {
        private bool _initialized;

        public void Initialize(
            IServiceProvider serviceProvider)
        {
            if (_initialized)
            {
                return;
            }

            if (serviceProvider == null)
            {
                throw new ArgumentNullException(
                    nameof(serviceProvider));
            }

            IGameFlow gameFlow =
                serviceProvider
                    .GetRequiredService<IGameFlow>();

            _initialized = true;

            gameFlow
                .RunAsync(
                    this.GetCancellationTokenOnDestroy())
                .Forget(
                    Debug.LogException);
        }
    }
}
