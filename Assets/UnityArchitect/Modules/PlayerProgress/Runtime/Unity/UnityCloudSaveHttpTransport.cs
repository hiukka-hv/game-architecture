using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Threading;
using UnityEngine.Networking;

namespace UnityArchitect.Platforms.Unity.PlayerProgress
{
    // The dispatcher must remain alive until every returned task has completed.
    internal sealed class UnityCloudSaveHttpTransport : ICloudSaveHttpTransport, UnityCloudSaveCandidateWriter.ITransport
    {
        internal const string ServiceHost = "cloud-save.services.api.unity.com";
        private readonly IMainThreadDispatcher _dispatcher;
        private readonly bool _allowLoopbackForTests;
        private readonly UnityCloudSaveCapacityOptions _options;
        private readonly UnityCloudSaveTimingOptions _timing;

        internal UnityCloudSaveHttpTransport(
            IMainThreadDispatcher dispatcher,
            bool allowLoopbackForTests = false)
            : this(dispatcher, UnityCloudSaveCapacityOptions.Legacy(1024 * 1024), allowLoopbackForTests)
        {
        }

        internal UnityCloudSaveHttpTransport(IMainThreadDispatcher dispatcher,
            UnityCloudSaveCapacityOptions options, bool allowLoopbackForTests = false,
            UnityCloudSaveTimingOptions timing = null)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _timing = timing ?? new UnityCloudSaveTimingOptions();
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _allowLoopbackForTests = allowLoopbackForTests;
        }

        public Task<Response> GetAsync(Uri uri, string accessToken, string environmentId,
            int maximumBytes, TimeSpan timeout, CancellationToken cancellationToken)
            => SendAsync(uri, accessToken, environmentId, maximumBytes, timeout, null, cancellationToken);

        public Task<Response> PostAsync(Uri uri, string accessToken, string environmentId, byte[] body,
            CancellationToken cancellationToken)
        {
            if (body == null || body.Length == 0)
            {
                throw new ArgumentException("Invalid cloud upload size.", nameof(body));
            }
            if (body.Length > _options.MaximumRequestBytes)
            {
                throw new PlayerProgressCapacityExceededException(
                    PlayerProgressCapacityKind.CloudRequest, _options.MaximumRequestBytes);
            }
            return SendAsync(uri, accessToken, environmentId, Math.Min(8192, _options.MaximumResponseBytes),
                _timing.UploadTimeout,
                (byte[])body.Clone(), cancellationToken);
        }

        private async Task<Response> SendAsync(Uri uri, string accessToken, string environmentId,
            int maximumBytes, TimeSpan timeout, byte[] body, CancellationToken cancellationToken)
        {
            bool isService = uri != null && uri.IsAbsoluteUri && uri.Scheme == "https" &&
                uri.Host == ServiceHost && uri.IsDefaultPort && string.IsNullOrEmpty(uri.UserInfo);
            bool isTest = _allowLoopbackForTests && uri != null && uri.IsAbsoluteUri &&
                uri.Scheme == "http" && uri.Host == "127.0.0.1" && string.IsNullOrEmpty(uri.UserInfo);
            if ((!isService && !isTest) || maximumBytes < 1 || maximumBytes > _options.MaximumResponseBytes ||
                timeout <= TimeSpan.Zero || timeout > TimeSpan.FromSeconds(int.MaxValue) ||
                !IsHeaderValue(accessToken) || !IsHeaderValue(environmentId))
            {
                throw new ArgumentException("Invalid Cloud Save request configuration.");
            }

            UnityWebRequest request = null;
            BoundedDownloadHandler handler = null;
            Stopwatch elapsed = Stopwatch.StartNew();
            Error stopped = Error.None;
            try
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return new Response(Error.Canceled);
                }

                await _dispatcher.InvokeAsync(() =>
                {
                    if (cancellationToken.IsCancellationRequested || elapsed.Elapsed >= timeout)
                    {
                        stopped = cancellationToken.IsCancellationRequested ? Error.Canceled : Error.Timeout;
                        return;
                    }
                    handler = new BoundedDownloadHandler(maximumBytes);
                    request = new UnityWebRequest(uri.AbsoluteUri, body == null ? "GET" : "POST", handler,
                        body == null ? null : new UploadHandlerRaw(body));
                    request.redirectLimit = 0;
                    request.timeout = Math.Max(1, (int)Math.Ceiling(timeout.TotalSeconds));
                    request.SetRequestHeader("Authorization", "Bearer " + accessToken);
                    // Player bearer tokens carry the UGS environment; the captured ID is local context.
                    request.SetRequestHeader("Accept", "application/json");
                    if (body != null)
                    {
                        request.SetRequestHeader("Content-Type", "application/json");
                    }
                    request.SendWebRequest();
                }).ConfigureAwait(false);

                if (request == null)
                {
                    return new Response(stopped);
                }

                while (true)
                {
                    bool isDone = await _dispatcher.InvokeAsync(() =>
                    {
                        if (stopped == Error.None && cancellationToken.IsCancellationRequested)
                        {
                            stopped = Error.Canceled;
                        }
                        if (stopped == Error.None && elapsed.Elapsed >= timeout)
                        {
                            stopped = Error.Timeout;
                        }
                        if (stopped != Error.None && !request.isDone)
                        {
                            request.Abort();
                        }
                        // Abort can finish asynchronously. Dispose in finally without waiting another poll.
                        return stopped != Error.None || request.isDone;
                    }).ConfigureAwait(false);
                    if (isDone)
                    {
                        break;
                    }
                    TimeSpan remaining = timeout - elapsed.Elapsed;
                    if (remaining > TimeSpan.Zero && stopped == Error.None)
                    {
                        TimeSpan delay = remaining < _timing.PollInterval ? remaining : _timing.PollInterval;
                        try
                        {
                            await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
                        }
                        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                        {
                            // Wake the dispatcher loop to abort; do not complete before native cleanup.
                        }
                    }
                }

                return await _dispatcher.InvokeAsync(() =>
                {
                    if (stopped != Error.None)
                    {
                        return new Response(stopped);
                    }
                    if (handler.HasOverflow)
                    {
                        return new Response(Error.TooLarge);
                    }
                    if (request.result != UnityWebRequest.Result.Success || request.responseCode != 200)
                    {
                        return new Response(Error.Http, request.responseCode);
                    }
                    return new Response(Error.None, request.responseCode, handler.CopyBytes());
                }).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Native errors may contain URLs, response bodies or credentials. Do not surface them.
                return new Response(Error.Transport);
            }
            finally
            {
                // No early cancellation completion: release native ownership before completing the task.
                if (request != null || handler != null)
                {
                    await _dispatcher.InvokeAsync(() =>
                    {
                        if (request != null)
                        {
                            if (stopped == Error.None && !request.isDone)
                            {
                                request.Abort();
                            }
                            request.Dispose();
                        }
                        else
                        {
                            handler?.Dispose();
                        }
                    }).ConfigureAwait(false);
                }
            }
        }

        private static bool IsHeaderValue(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > 8192)
            {
                return false;
            }
            foreach (char character in value)
            {
                if (character < 33 || character > 126)
                {
                    return false;
                }
            }
            return true;
        }

        internal enum Error
        {
            None,
            Canceled,
            Timeout,
            TooLarge,
            Http,
            Transport
        }

        internal sealed class Response
        {
            internal Response(Error error, long statusCode = 0, byte[] bytes = null)
            {
                Failure = error;
                StatusCode = statusCode;
                Bytes = bytes ?? Array.Empty<byte>();
            }

            internal Error Failure { get; }
            internal long StatusCode { get; }
            internal byte[] Bytes { get; }
        }

        private sealed class BoundedDownloadHandler : DownloadHandlerScript
        {
            private readonly byte[] _bytes;
            private int _length;

            internal BoundedDownloadHandler(int maximumBytes) : base(new byte[8192])
            {
                _bytes = new byte[maximumBytes];
            }

            internal bool HasOverflow { get; private set; }

            internal byte[] CopyBytes()
            {
                byte[] result = new byte[_length];
                Buffer.BlockCopy(_bytes, 0, result, 0, _length);
                return result;
            }

            protected override bool ReceiveData(byte[] data, int dataLength)
            {
                if (dataLength < 0 || dataLength > _bytes.Length - _length)
                {
                    HasOverflow = true;
                    return false;
                }
                if (dataLength > 0)
                {
                    Buffer.BlockCopy(data, 0, _bytes, _length, dataLength);
                    _length += dataLength;
                }
                return true;
            }
        }
    }
}
