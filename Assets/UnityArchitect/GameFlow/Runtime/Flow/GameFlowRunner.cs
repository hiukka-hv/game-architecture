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
        IUnityApplicationStartConsumer
    {
        private IGameFlow _gameFlow;
        private bool _initialized;
        private bool _started;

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

            _gameFlow =
                serviceProvider
                    .GetRequiredService<IGameFlow>();

            _initialized = true;
        }

        public void StartApplication()
        {
            if (!_initialized)
            {
                throw new InvalidOperationException(
                    "Game flow runner must be initialized before startup.");
            }

            if (_started)
            {
                return;
            }

            _started = true;

            _gameFlow
                .RunAsync(
                    this.GetCancellationTokenOnDestroy())
                .Forget(
                    Debug.LogException);
        }
    }
}
