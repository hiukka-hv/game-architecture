using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Unity.Services.Authentication;
using UnityEngine.Networking;
using UnityArchitect.Platforms.Unity.PlayerProgress;
using UnityArchitect.Systems.Authentication;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Threading;

namespace Game.Persistent
{
    /// <summary>Calls the read-only Cloud Code gateway as the current caller, never as the source player.</summary>
    public sealed class UnityCloudCodeProgressQaLookupProvider : IPlayerProgressQaLookupProvider
    {
        private const string ServiceHost = "cloud-code.services.api.unity.com";
        private readonly IMainThreadDispatcher _dispatcher;
        private readonly UnityCloudSaveCapacityOptions _options;
        private readonly UnityCloudSaveTimingOptions _timing;
        private readonly Func<PlayerAuthenticationSession> _session;
        private readonly Func<string> _token;
        private readonly Func<Uri, string, byte[], CancellationToken, Task<byte[]>> _send;
        private readonly string _scriptName;
        private readonly string _functionName;
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        private Task _pending = Task.CompletedTask;
        private bool _isClosing;
        private PlayerAuthenticationSession _lastSession;
        private string _contextId;
        private long _contextGeneration;
        private Task _close;

        public UnityCloudCodeProgressQaLookupProvider(PlayerCloudRuntime runtime,
            IMainThreadDispatcher dispatcher, string scriptName,
            UnityCloudSaveCapacityOptions options, UnityCloudSaveTimingOptions timing)
            : this(() => runtime.CurrentSession, () =>
            {
                PlayerAuthenticationSession session = runtime.CurrentSession;
                IAuthenticationService authentication = AuthenticationService.Instance;
                return session != null && authentication.IsSignedIn && authentication.PlayerId == session.SubjectId
                    ? authentication.AccessToken : null;
            }, dispatcher, scriptName, options, timing)
        {
            if (runtime == null)
            {
                throw new ArgumentNullException(nameof(runtime));
            }
        }

        public UnityCloudCodeProgressQaLookupProvider(PlayerCloudRuntime runtime,
            IMainThreadDispatcher dispatcher, string moduleName, string functionName,
            UnityCloudSaveCapacityOptions options, UnityCloudSaveTimingOptions timing)
            : this(() => runtime.CurrentSession, () =>
            {
                PlayerAuthenticationSession session = runtime.CurrentSession;
                IAuthenticationService authentication = AuthenticationService.Instance;
                return session != null && authentication.IsSignedIn && authentication.PlayerId == session.SubjectId
                    ? authentication.AccessToken : null;
            }, dispatcher, moduleName, options, timing, null, functionName)
        {
            if (runtime == null)
            {
                throw new ArgumentNullException(nameof(runtime));
            }
        }

        internal UnityCloudCodeProgressQaLookupProvider(Func<PlayerAuthenticationSession> session,
            Func<string> token, IMainThreadDispatcher dispatcher, string scriptName,
            UnityCloudSaveCapacityOptions options, UnityCloudSaveTimingOptions timing,
            Func<Uri, string, byte[], CancellationToken, Task<byte[]>> send = null, string functionName = null)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _token = token ?? throw new ArgumentNullException(nameof(token));
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _timing = timing ?? throw new ArgumentNullException(nameof(timing));
            UnityPlayerProgressQaLookupConfig.ValidateScriptName(scriptName);
            if (functionName != null)
            {
                UnityCloudCodeProgressLookupConfig.ValidateRoute(scriptName, functionName);
            }
            _scriptName = scriptName;
            _functionName = functionName;
            _send = send ?? ((uri, bearer, body, ct) => SendAsync(uri, bearer, string.Empty,
                _options.MaximumResponseBytes, _timing.ReadTimeout, body, ct));
        }

        public string ContextId
        {
            get
            {
                PlayerAuthenticationSession session = _isClosing ? null : _session();
                if (!ReferenceEquals(session, _lastSession))
                {
                    _lastSession = session;
                    _contextGeneration++;
                    _contextId = session == null ? null : session.Authority + "|" + session.EnvironmentId + "|" +
                        session.SubjectId + "|" + session.ProviderId + "|" + _contextGeneration;
                }
                return _contextId;
            }
        }

        public string UnavailableReason => ContextId == null
            ? "Sign in as a configured QA caller before looking up a player." : string.Empty;

        public Task<PlayerProgressCloudReadResult> FetchAsync(string playerId, CancellationToken cancellationToken)
        {
            if (!_dispatcher.IsMainThread || _isClosing || !_pending.IsCompleted)
            {
                throw new InvalidOperationException("Lookup requires a ready main-thread owner.");
            }
            PlayerAuthenticationSession session = _session();
            if (session == null || !session.Authority.StartsWith("ugs/", StringComparison.Ordinal) ||
                !IsHeaderValue(_token()))
            {
                throw new InvalidOperationException("Unity QA caller authentication is unavailable.");
            }
            PlayerProgressProfile source = new PlayerProgressProfile(session.EnvironmentId,
                session.Authority, playerId, PlayerProgressProfileKind.Player);
            _pending = FetchCoreAsync(source, ContextId, _token(), cancellationToken);
            return (Task<PlayerProgressCloudReadResult>)_pending;
        }

        public Task CloseAsync() => _close ?? (_close = CloseCoreAsync());

        private async Task CloseCoreAsync()
        {
            if (!_isClosing)
            {
                _isClosing = true;
                _lifetime.Cancel();
            }
            try
            {
                await _pending;
            }
            catch (Exception)
            {
                // Fetch owns its sanitized result; close still drains native request ownership.
            }
            _lifetime.Dispose();
        }

        private async Task<PlayerProgressCloudReadResult> FetchCoreAsync(PlayerProgressProfile source,
            string context, string bearer, CancellationToken cancellationToken)
        {
            using (CancellationTokenSource cancellation =
                CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token))
            {
                try
                {
                    Uri uri = new Uri("https://" + ServiceHost + "/v1/projects/" +
                        Uri.EscapeDataString(source.Authority.Substring("ugs/".Length)) +
                        (_functionName == null ? "/scripts/" : "/modules/") +
                        Uri.EscapeDataString(_scriptName) +
                        (_functionName == null ? string.Empty : "/" + Uri.EscapeDataString(_functionName)));
                    byte[] body = Encoding.UTF8.GetBytes(new JObject
                    {
                        ["params"] = new JObject { ["playerId"] = source.SubjectId }
                    }.ToString(Formatting.None));
                    byte[] response = await _send(uri, bearer, body, cancellation.Token).ConfigureAwait(false);
                    bool isCurrent = await _dispatcher.InvokeAsync(() => context == ContextId).ConfigureAwait(false);
                    if (!isCurrent)
                    {
                        return Failure(source, PlayerProgressCloudReadStatus.StaleSession);
                    }
                    cancellation.Token.ThrowIfCancellationRequested();
                    return DecodeResponse(source, response, _options);
                }
                catch (OperationCanceledException)
                {
                    return Failure(source, PlayerProgressCloudReadStatus.Canceled);
                }
                catch (TimeoutException)
                {
                    return Failure(source, PlayerProgressCloudReadStatus.Timeout);
                }
                catch (Exception)
                {
                    return Failure(source, cancellation.IsCancellationRequested
                        ? PlayerProgressCloudReadStatus.Canceled : PlayerProgressCloudReadStatus.Incomplete);
                }
            }
        }

        internal static PlayerProgressCloudReadResult DecodeResponse(PlayerProgressProfile source,
            byte[] response, UnityCloudSaveCapacityOptions options)
        {
            try
            {
                if (response == null || response.Length > options.MaximumResponseBytes)
                {
                    return Failure(source, PlayerProgressCloudReadStatus.LimitExceeded);
                }
                JObject output = JObject.Parse(new UTF8Encoding(false, true).GetString(response))["output"] as JObject;
                if (output == null || (int?)output["version"] != 1 ||
                    (string)output["projectId"] != source.Authority.Substring("ugs/".Length) ||
                    (string)output["environmentId"] != source.EnvironmentId ||
                    (string)output["playerId"] != source.SubjectId)
                {
                    return Failure(source, PlayerProgressCloudReadStatus.IdentityMismatch);
                }
                if ((string)output["status"] != "Observed")
                {
                    return Failure(source, (string)output["status"] == "LimitExceeded"
                        ? PlayerProgressCloudReadStatus.LimitExceeded : PlayerProgressCloudReadStatus.Incomplete);
                }
                JArray items = output["entries"] as JArray;
                if (items == null || items.Count > 16)
                {
                    return Failure(source, PlayerProgressCloudReadStatus.InvalidData);
                }
                List<UnityCloudSaveProgressSnapshotDecoder.Entry> entries =
                    new List<UnityCloudSaveProgressSnapshotDecoder.Entry>();
                foreach (JToken item in items)
                {
                    entries.Add(new UnityCloudSaveProgressSnapshotDecoder.Entry((string)item["key"],
                        (string)item["writeLock"], (string)item["payload"]));
                }
                return new UnityCloudSaveProgressSnapshotDecoder(options).Decode(source, entries);
            }
            catch (Exception)
            {
                return Failure(source, PlayerProgressCloudReadStatus.InvalidData);
            }
        }

        private static PlayerProgressCloudReadResult Failure(PlayerProgressProfile source,
            PlayerProgressCloudReadStatus status)
            => new PlayerProgressCloudReadResult(source, status, Array.Empty<PlayerProgressCloudCandidate>());

        private async Task<byte[]> SendAsync(Uri uri, string accessToken, string environmentId,
            int maximumBytes, TimeSpan timeout, byte[] body, CancellationToken cancellationToken)
        {
            if (uri == null || uri.Scheme != "https" || uri.Host != ServiceHost || !uri.IsDefaultPort ||
                !string.IsNullOrEmpty(uri.UserInfo) || !IsHeaderValue(accessToken))
            {
                throw new ArgumentException("Invalid Cloud Code request.");
            }

            var transfer = new Transfer();

            try
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    throw new OperationCanceledException(cancellationToken);
                }

                await _dispatcher.InvokeAsync(
                    () => StartRequest(transfer, uri, accessToken, maximumBytes, timeout, body, cancellationToken))
                    .ConfigureAwait(false);

                if (transfer.Request == null)
                {
                    throw CreateStopException(transfer.Stopped, cancellationToken);
                }

                await PollUntilDoneAsync(transfer, timeout, cancellationToken);
                return await _dispatcher.InvokeAsync(() => ReadResponse(transfer, cancellationToken))
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (TimeoutException)
            {
                throw;
            }
            catch (Exception)
            {
                // Native errors may contain URLs, response bodies or credentials. Do not surface them.
                throw new InvalidOperationException("Cloud Code transport failed.");
            }
            finally
            {
                // No early cancellation completion: release native ownership before completing the task.
                if (transfer.Request != null || transfer.Handler != null)
                {
                    await _dispatcher.InvokeAsync(() => ReleaseNative(transfer)).ConfigureAwait(false);
                }
            }
        }

        /// <summary>Runs on the main thread: creates and sends the request unless the deadline already passed.</summary>
        private static void StartRequest(
            Transfer transfer,
            Uri uri,
            string accessToken,
            int maximumBytes,
            TimeSpan timeout,
            byte[] body,
            CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested || transfer.Elapsed.Elapsed >= timeout)
            {
                transfer.Stopped = cancellationToken.IsCancellationRequested ? Error.Canceled : Error.Timeout;
                return;
            }

            transfer.Handler = new BoundedDownloadHandler(maximumBytes);
            UnityWebRequest request = new UnityWebRequest(
                uri.AbsoluteUri,
                body == null ? "GET" : "POST",
                transfer.Handler,
                body == null ? null : new UploadHandlerRaw(body));
            transfer.Request = request;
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
        }

        private async Task PollUntilDoneAsync(Transfer transfer, TimeSpan timeout, CancellationToken cancellationToken)
        {
            while (true)
            {
                bool isDone = await _dispatcher.InvokeAsync(() => CheckProgress(transfer, timeout, cancellationToken))
                    .ConfigureAwait(false);

                if (isDone)
                {
                    return;
                }

                TimeSpan remaining = timeout - transfer.Elapsed.Elapsed;

                if (remaining <= TimeSpan.Zero || transfer.Stopped != Error.None)
                {
                    continue;
                }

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

        /// <summary>Runs on the main thread: records cancellation or timeout, aborts, and reports completion.</summary>
        private static bool CheckProgress(Transfer transfer, TimeSpan timeout, CancellationToken cancellationToken)
        {
            if (transfer.Stopped == Error.None && cancellationToken.IsCancellationRequested)
            {
                transfer.Stopped = Error.Canceled;
            }

            if (transfer.Stopped == Error.None && transfer.Elapsed.Elapsed >= timeout)
            {
                transfer.Stopped = Error.Timeout;
            }

            if (transfer.Stopped != Error.None && !transfer.Request.isDone)
            {
                transfer.Request.Abort();
            }

            // Abort can finish asynchronously. Dispose in finally without waiting another poll.
            return transfer.Stopped != Error.None || transfer.Request.isDone;
        }

        private static byte[] ReadResponse(Transfer transfer, CancellationToken cancellationToken)
        {
            if (transfer.Stopped != Error.None)
            {
                throw CreateStopException(transfer.Stopped, cancellationToken);
            }

            if (transfer.Handler.HasOverflow)
            {
                throw new InvalidOperationException("Cloud Code response exceeded capacity.");
            }

            UnityWebRequest request = transfer.Request;

            if (request.result != UnityWebRequest.Result.Success || request.responseCode != 200)
            {
                throw new InvalidOperationException("Cloud Code HTTP request failed.");
            }

            return transfer.Handler.CopyBytes();
        }

        private static Exception CreateStopException(Error stopped, CancellationToken cancellationToken)
        {
            return stopped == Error.Timeout
                ? new TimeoutException("Cloud Code deadline exceeded.")
                : (Exception)new OperationCanceledException(cancellationToken);
        }

        private static void ReleaseNative(Transfer transfer)
        {
            if (transfer.Request != null)
            {
                if (transfer.Stopped == Error.None && !transfer.Request.isDone)
                {
                    transfer.Request.Abort();
                }

                transfer.Request.Dispose();
            }
            else
            {
                transfer.Handler?.Dispose();
            }
        }

        /// <summary>The native request, its bounded handler and the stop reason of one Cloud Code call.</summary>
        private sealed class Transfer
        {
            public UnityWebRequest Request { get; set; }
            public BoundedDownloadHandler Handler { get; set; }
            public Stopwatch Elapsed { get; } = Stopwatch.StartNew();
            public Error Stopped { get; set; }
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

        private enum Error
        {
            None,
            Canceled,
            Timeout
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
