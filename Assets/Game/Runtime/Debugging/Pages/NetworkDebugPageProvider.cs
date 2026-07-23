using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.Network;

namespace Game.Debugging
{
    internal sealed class NetworkDebugPageProvider :
        IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;
        private int _retryAttempts;
        private string _retryResult = "Not executed";
        private long _elapsedMilliseconds;

        public string Id => "network";
        public string DisplayName => "Network";
        public int Order => 26;

        public NetworkDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("Connectivity")
                .Value(
                    "Connection",
                    () => GetStatus().ConnectionType.ToString())
                .Value(
                    "Reachable",
                    () => GetStatus().IsReachable.ToString())
                .Value(
                    "Meaning",
                    () => "Transport only; server health is not guaranteed")
                .Header("Retry Probe")
                .Value("Attempts", () => _retryAttempts.ToString())
                .Value("Result", () => _retryResult)
                .Value(
                    "Elapsed",
                    () => $"{_elapsedMilliseconds} ms")
                .Button("Succeed On Third Attempt", RunSuccessProbeAsync)
                .Button(
                    "Reject Non-Retryable Error",
                    RunFilteredProbeAsync)
                .Button(
                    "Retry Internal Timeout",
                    RunInternalTimeoutProbeAsync)
                .Build();
        }

        private Task RunSuccessProbeAsync(CancellationToken token)
        {
            return RunProbeAsync(
                async cancellationToken =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await Task.Yield();

                    if (_retryAttempts < 3)
                    {
                        throw new InvalidOperationException(
                            $"Expected failure #{_retryAttempts}.");
                    }
                },
                new RetryOptions(
                    3,
                    TimeSpan.FromMilliseconds(150),
                    2d,
                    TimeSpan.FromMilliseconds(500),
                    0.15d,
                    (exception, attempt) =>
                        exception is InvalidOperationException),
                "Succeeded on third attempt",
                token);
        }

        private async Task RunFilteredProbeAsync(CancellationToken token)
        {
            try
            {
                await RunProbeAsync(
                    cancellationToken =>
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        throw new ArgumentException(
                            "Expected non-retryable failure.");
                    },
                    new RetryOptions(
                        3,
                        TimeSpan.FromMilliseconds(100),
                        shouldRetry: (exception, attempt) =>
                            exception is InvalidOperationException),
                    "Unexpected success",
                    token);
            }
            catch (ArgumentException)
            {
                _retryResult = "Rejected after one attempt";
            }
        }

        private Task RunInternalTimeoutProbeAsync(
            CancellationToken token)
        {
            return RunProbeAsync(
                cancellationToken =>
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (_retryAttempts == 1)
                    {
                        throw new TaskCanceledException(
                            "Expected operation-local timeout.");
                    }

                    return Task.CompletedTask;
                },
                new RetryOptions(
                    2,
                    TimeSpan.FromMilliseconds(100),
                    shouldRetry: (exception, attempt) =>
                        exception is TaskCanceledException),
                "Internal timeout retried",
                token);
        }

        private async Task RunProbeAsync(
            Func<CancellationToken, Task> operation,
            RetryOptions options,
            string successMessage,
            CancellationToken token)
        {
            _retryAttempts = 0;
            _retryResult = "Running";
            Stopwatch stopwatch = Stopwatch.StartNew();

            try
            {
                await GetRetry().ExecuteAsync(
                    async cancellationToken =>
                    {
                        _retryAttempts++;
                        await operation(cancellationToken);
                    },
                    options,
                    token);
                _retryResult = successMessage;
            }
            finally
            {
                stopwatch.Stop();
                _elapsedMilliseconds = stopwatch.ElapsedMilliseconds;
            }
        }

        private INetworkStatus GetStatus()
        {
            return _services.Get<INetworkStatus>();
        }

        private IRetryExecutor GetRetry()
        {
            return _services.Get<IRetryExecutor>();
        }
    }
}
