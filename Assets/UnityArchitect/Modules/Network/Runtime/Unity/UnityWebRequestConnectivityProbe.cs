using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using UnityArchitect.Systems.Network;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Network
{
    internal sealed class UnityWebRequestConnectivityProbe :
        IConnectivityProbe
    {
        private readonly IMainThreadDispatcher _dispatcher;
        private readonly UnityConnectivityProbeOptions _options;

        public UnityWebRequestConnectivityProbe(
            IMainThreadDispatcher dispatcher,
            UnityConnectivityProbeOptions options)
        {
            _dispatcher = dispatcher
                ?? throw new ArgumentNullException(nameof(dispatcher));
            _options = options
                ?? throw new ArgumentNullException(nameof(options));
        }

        public Task<ConnectivityProbeResult> CheckAsync(
            CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled<ConnectivityProbeResult>(
                    cancellationToken);
            }

            if (_dispatcher.IsMainThread)
            {
                return StartRequest(cancellationToken);
            }

            return StartRequestFromBackgroundAsync(
                cancellationToken);
        }

        private async Task<ConnectivityProbeResult>
            StartRequestFromBackgroundAsync(
                CancellationToken cancellationToken)
        {
            Task<ConnectivityProbeResult> requestTask =
                await _dispatcher.InvokeAsync(
                        () => StartRequest(cancellationToken),
                        cancellationToken)
                    .ConfigureAwait(false);

            return await requestTask.ConfigureAwait(false);
        }

        private Task<ConnectivityProbeResult> StartRequest(
            CancellationToken cancellationToken)
        {
            if (!_dispatcher.IsMainThread)
            {
                throw new InvalidOperationException(
                    "Unity connectivity requests must start on the Unity main thread.");
            }

            UnityWebRequest request = null;

            try
            {
                request = UnityWebRequest.Get(
                    _options.Endpoint.AbsoluteUri);
                request.timeout = _options.GetTimeoutSeconds();

                return new RequestOperation(
                        request,
                        _options.ExpectedStatusCode,
                        _dispatcher,
                        cancellationToken)
                    .Start();
            }
            catch (Exception exception)
            {
                request?.Dispose();

                return Task.FromResult(
                    new ConnectivityProbeResult(
                        ConnectivityProbeStatus.Failed,
                        detail: exception.Message));
            }
        }

        private sealed class RequestOperation
        {
            private readonly object _gate = new object();
            private readonly UnityWebRequest _request;
            private readonly long _expectedStatusCode;
            private readonly IMainThreadDispatcher _dispatcher;
            private readonly CancellationToken _cancellationToken;
            private readonly TaskCompletionSource<ConnectivityProbeResult>
                _completion =
                    new TaskCompletionSource<ConnectivityProbeResult>(
                        TaskCreationOptions.RunContinuationsAsynchronously);

            private CancellationTokenRegistration _registration;
            private bool _finished;

            public RequestOperation(
                UnityWebRequest request,
                long expectedStatusCode,
                IMainThreadDispatcher dispatcher,
                CancellationToken cancellationToken)
            {
                _request = request
                    ?? throw new ArgumentNullException(nameof(request));
                _expectedStatusCode = expectedStatusCode;
                _dispatcher = dispatcher
                    ?? throw new ArgumentNullException(nameof(dispatcher));
                _cancellationToken = cancellationToken;
            }

            public Task<ConnectivityProbeResult> Start()
            {
                if (_cancellationToken.IsCancellationRequested)
                {
                    _request.Dispose();
                    return Task.FromCanceled<ConnectivityProbeResult>(
                        _cancellationToken);
                }

                UnityWebRequestAsyncOperation operation;

                try
                {
                    operation = _request.SendWebRequest();
                }
                catch (Exception exception)
                {
                    _request.Dispose();
                    return Task.FromResult(
                        new ConnectivityProbeResult(
                            ConnectivityProbeStatus.Failed,
                            detail: exception.Message));
                }

                operation.completed += HandleCompleted;
                _registration = _cancellationToken.Register(
                    HandleCancellation);

                bool finished;
                lock (_gate)
                {
                    finished = _finished;
                }

                if (finished)
                {
                    _registration.Dispose();
                }
                else if (operation.isDone)
                {
                    HandleCompleted(operation);
                }

                return _completion.Task;
            }

            private void HandleCancellation()
            {
                _completion.TrySetCanceled(_cancellationToken);

                if (_dispatcher.IsMainThread)
                {
                    AbortOnMainThread();
                    return;
                }

                _dispatcher.TryPost(AbortOnMainThread);
            }

            private void AbortOnMainThread()
            {
                lock (_gate)
                {
                    if (_finished)
                    {
                        return;
                    }
                }

                _request.Abort();
            }

            private void HandleCompleted(AsyncOperation _)
            {
                lock (_gate)
                {
                    if (_finished)
                    {
                        return;
                    }

                    _finished = true;
                }

                ConnectivityProbeResult result = ClassifyResponse();
                _registration.Dispose();
                _request.Dispose();
                _completion.TrySetResult(result);
            }

            private ConnectivityProbeResult ClassifyResponse()
            {
                long responseCode =
                    _request.responseCode > 0L
                        ? _request.responseCode
                        : 0L;

                if (_request.result == UnityWebRequest.Result.Success &&
                    responseCode == _expectedStatusCode)
                {
                    return new ConnectivityProbeResult(
                        ConnectivityProbeStatus.Online,
                        responseCode);
                }

                if (_request.result ==
                    UnityWebRequest.Result.ConnectionError)
                {
                    return new ConnectivityProbeResult(
                        ConnectivityProbeStatus.InternetUnreachable,
                        responseCode,
                        _request.error);
                }

                if (_request.result ==
                        UnityWebRequest.Result.ProtocolError &&
                    responseCode >= 500L)
                {
                    return new ConnectivityProbeResult(
                        ConnectivityProbeStatus.ServiceUnavailable,
                        responseCode,
                        _request.error);
                }

                if (_request.result ==
                    UnityWebRequest.Result.DataProcessingError)
                {
                    return new ConnectivityProbeResult(
                        ConnectivityProbeStatus.Failed,
                        responseCode,
                        _request.error);
                }

                return new ConnectivityProbeResult(
                    ConnectivityProbeStatus.UnexpectedResponse,
                    responseCode,
                    $"Expected HTTP {_expectedStatusCode} but received " +
                    $"{responseCode}. {_request.error}".Trim());
            }
        }
    }
}
