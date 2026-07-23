using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.Network;

namespace Game.Debugging
{
    internal sealed class RuntimeServicesDebugPageProvider :
        IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;
        private int _retryAttempts;
        private string _retryResult = "Not executed";

        public string Id => "runtime-services";
        public string DisplayName => "Services";
        public int Order => 7;

        public RuntimeServicesDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("Network and Retry")
                .Value(
                    "Connection",
                    () => _services.Get<INetworkStatus>().ConnectionType.ToString())
                .Value(
                    "Reachable",
                    () => _services.Get<INetworkStatus>().IsReachable.ToString())
                .Value("Retry Attempts", () => _retryAttempts.ToString())
                .Value("Retry Result", () => _retryResult)
                .Button("Retry Probe (Succeeds on 3rd)", RunRetryProbeAsync)
                .Build();
        }

        private async Task RunRetryProbeAsync(CancellationToken token)
        {
            _retryAttempts = 0;
            _retryResult = "Running";

            await _services.Get<IRetryExecutor>().ExecuteAsync(
                cancellationToken =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    _retryAttempts++;

                    if (_retryAttempts < 3)
                    {
                        throw new InvalidOperationException(
                            $"Expected probe failure #{_retryAttempts}.");
                    }

                    return Task.CompletedTask;
                },
                new RetryOptions(
                    3,
                    TimeSpan.FromMilliseconds(150),
                    2,
                    TimeSpan.FromSeconds(1),
                    jitterFactor: 0.15d,
                    shouldRetry: (exception, attempt) =>
                        exception is InvalidOperationException),
                token);

            _retryResult = "Succeeded";
        }

    }

}
