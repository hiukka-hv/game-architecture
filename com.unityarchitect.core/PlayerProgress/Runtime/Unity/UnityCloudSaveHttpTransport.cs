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
        private const string LoopbackHost = "127.0.0.1";
        private const int MaximumHeaderValueLength = 8192;
        private const int ReceiveBufferBytes = 8192;
        private const int MaximumUploadResponseBytes = 8192;
        private readonly IMainThreadDispatcher _dispatcher;
        private readonly bool _allowLoopbackForTests;
        private readonly UnityCloudSaveCapacityOptions _options;
        private readonly UnityCloudSaveTimingOptions _timing;

        internal UnityCloudSaveHttpTransport(IMainThreadDispatcher dispatcher, bool allowLoopbackForTests = false)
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
            return SendAsync(uri, accessToken, environmentId, Math.Min(MaximumUploadResponseBytes, _options.MaximumResponseBytes),
                _timing.UploadTimeout,
                (byte[])body.Clone(), cancellationToken);
        }

        private async Task<Response> SendAsync(Uri uri, string accessToken, string environmentId,
            int maximumBytes, TimeSpan timeout, byte[] body, CancellationToken cancellationToken)
        {
            ValidateRequest(uri, accessToken, environmentId, maximumBytes, timeout);

            var attempt = new Attempt(timeout, cancellationToken);
            try
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return new Response(Error.Canceled);
                }

                await _dispatcher.InvokeAsync(() => Start(attempt, uri, accessToken, maximumBytes, body))
                    .ConfigureAwait(false);
                if (attempt.Request == null)
                {
                    return new Response(attempt.Stopped);
                }

                await WaitUntilDoneAsync(attempt).ConfigureAwait(false);
                return await _dispatcher.InvokeAsync(() => ReadResponse(attempt)).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Native errors may contain URLs, response bodies or credentials. Do not surface them.
                return new Response(Error.Transport);
            }
            finally
            {
                // No early cancellation completion: release native ownership before completing the task.
                if (attempt.Request != null || attempt.Handler != null)
                {
                    await _dispatcher.InvokeAsync(() => Release(attempt)).ConfigureAwait(false);
                }
            }
        }

        private void ValidateRequest(Uri uri, string accessToken, string environmentId,
            int maximumBytes, TimeSpan timeout)
        {
            bool isService = uri != null && uri.IsAbsoluteUri && uri.Scheme == "https" &&
                uri.Host == ServiceHost && uri.IsDefaultPort && string.IsNullOrEmpty(uri.UserInfo);
            bool isTest = _allowLoopbackForTests && uri != null && uri.IsAbsoluteUri &&
                uri.Scheme == "http" && uri.Host == LoopbackHost && string.IsNullOrEmpty(uri.UserInfo);
            if ((!isService && !isTest) || maximumBytes < 1 || maximumBytes > _options.MaximumResponseBytes ||
                timeout <= TimeSpan.Zero || timeout > TimeSpan.FromSeconds(int.MaxValue) ||
                !IsHeaderValue(accessToken) || !IsHeaderValue(environmentId))
            {
                throw new ArgumentException("Invalid Cloud Save request configuration.");
            }
        }

        // Main thread: creates and sends the request unless it was stopped before it started.
        private static void Start(Attempt attempt, Uri uri, string accessToken, int maximumBytes, byte[] body)
        {
            if (attempt.CancellationToken.IsCancellationRequested || attempt.Elapsed.Elapsed >= attempt.Timeout)
            {
                attempt.Stopped = attempt.CancellationToken.IsCancellationRequested ? Error.Canceled : Error.Timeout;
                return;
            }

            attempt.Handler = new BoundedDownloadHandler(maximumBytes);
            UnityWebRequest request = new UnityWebRequest(uri.AbsoluteUri, body == null ? "GET" : "POST",
                attempt.Handler, body == null ? null : new UploadHandlerRaw(body));
            attempt.Request = request;
            request.redirectLimit = 0;
            request.timeout = Math.Max(1, (int)Math.Ceiling(attempt.Timeout.TotalSeconds));
            request.SetRequestHeader("Authorization", "Bearer " + accessToken);
            // Player bearer tokens carry the UGS environment; the captured ID is local context.
            request.SetRequestHeader("Accept", "application/json");
            if (body != null)
            {
                request.SetRequestHeader("Content-Type", "application/json");
            }
            request.SendWebRequest();
        }

        private async Task WaitUntilDoneAsync(Attempt attempt)
        {
            while (!await _dispatcher.InvokeAsync(() => PollOnce(attempt)).ConfigureAwait(false))
            {
                TimeSpan remaining = attempt.Timeout - attempt.Elapsed.Elapsed;
                if (remaining <= TimeSpan.Zero || attempt.Stopped != Error.None)
                {
                    continue;
                }

                TimeSpan delay = remaining < _timing.PollInterval ? remaining : _timing.PollInterval;
                try
                {
                    await Task.Delay(delay, attempt.CancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (attempt.CancellationToken.IsCancellationRequested)
                {
                    // Wake the dispatcher loop to abort; do not complete before native cleanup.
                }
            }
        }

        // Main thread: records cancellation or timeout, aborts, and reports whether polling can stop.
        private static bool PollOnce(Attempt attempt)
        {
            if (attempt.Stopped == Error.None && attempt.CancellationToken.IsCancellationRequested)
            {
                attempt.Stopped = Error.Canceled;
            }
            if (attempt.Stopped == Error.None && attempt.Elapsed.Elapsed >= attempt.Timeout)
            {
                attempt.Stopped = Error.Timeout;
            }
            if (attempt.Stopped != Error.None && !attempt.Request.isDone)
            {
                attempt.Request.Abort();
            }
            // Abort can finish asynchronously. Dispose in finally without waiting another poll.
            return attempt.Stopped != Error.None || attempt.Request.isDone;
        }

        private static Response ReadResponse(Attempt attempt)
        {
            if (attempt.Stopped != Error.None)
            {
                return new Response(attempt.Stopped);
            }
            if (attempt.Handler.HasOverflow)
            {
                return new Response(Error.TooLarge);
            }
            UnityWebRequest request = attempt.Request;
            if (request.result != UnityWebRequest.Result.Success || request.responseCode != 200)
            {
                return new Response(Error.Http, request.responseCode);
            }
            return new Response(Error.None, request.responseCode, attempt.Handler.CopyBytes());
        }

        private static void Release(Attempt attempt)
        {
            if (attempt.Request == null)
            {
                attempt.Handler?.Dispose();
                return;
            }
            if (attempt.Stopped == Error.None && !attempt.Request.isDone)
            {
                attempt.Request.Abort();
            }
            attempt.Request.Dispose();
        }

        private static bool IsHeaderValue(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > MaximumHeaderValueLength)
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

        // Mutable state of one request. Request and Handler are touched on the main thread only.
        private sealed class Attempt
        {
            internal Attempt(TimeSpan timeout, CancellationToken cancellationToken)
            {
                Timeout = timeout;
                CancellationToken = cancellationToken;
            }

            internal TimeSpan Timeout { get; }
            internal CancellationToken CancellationToken { get; }
            internal Stopwatch Elapsed { get; } = Stopwatch.StartNew();
            internal UnityWebRequest Request { get; set; }
            internal BoundedDownloadHandler Handler { get; set; }
            internal Error Stopped { get; set; }
        }

        private sealed class BoundedDownloadHandler : DownloadHandlerScript
        {
            private readonly byte[] _bytes;
            private int _length;

            internal BoundedDownloadHandler(int maximumBytes) : base(new byte[ReceiveBufferBytes])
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
