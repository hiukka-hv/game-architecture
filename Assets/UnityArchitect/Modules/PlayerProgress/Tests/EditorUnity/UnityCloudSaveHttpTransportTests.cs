using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.PlayerProgress;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Threading;
using UnityEngine.TestTools;

namespace UnityArchitect.Platforms.Unity.PlayerProgress.Tests
{
    public sealed class UnityCloudSaveHttpTransportTests
    {
        [UnityTest]
        public IEnumerator Post_WhenConfiguredDeadlineExpires_AbortsAndClosesConnection()
        {
            return StopStalledRequestAsync(0);
        }

        [UnityTest]
        public IEnumerator Post_WhenCanceledDuringLongPoll_WakesAndClosesConnection()
        {
            return StopStalledRequestAsync(1);
        }

        [UnityTest]
        public IEnumerator Get_WhenRemainingDeadlineIsShorterThanPoll_StopsAtDeadline()
        {
            return StopStalledRequestAsync(2);
        }

        [Test]
        public async Task Get_WhenDeadlineExceedsFormerMinuteCap_AcceptsValidConfiguration()
        {
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                cancellation.Cancel();
                Dispatcher dispatcher = new Dispatcher();
                UnityCloudSaveHttpTransport.Response response = await new UnityCloudSaveHttpTransport(dispatcher, true)
                    .GetAsync(new Uri("http://127.0.0.1:12345/"), "test", "test", 100,
                        TimeSpan.FromSeconds(90), cancellation.Token);
                Assert.That(response.Failure, Is.EqualTo(UnityCloudSaveHttpTransport.Error.Canceled));
                Assert.That(dispatcher.Invocations, Is.Zero);
            }
        }

        private static IEnumerator StopStalledRequestAsync(int scenario)
        {
            Dispatcher dispatcher = new Dispatcher();
            TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            TaskCompletionSource<bool> received = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            using (CancellationTokenSource cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(12)))
            using (CancellationTokenSource caller = new CancellationTokenSource())
            {
                Task server = ObserveClosureAsync(listener, received, cleanup.Token);
                UnityCloudSaveTimingOptions timing = scenario == 0
                    ? new UnityCloudSaveTimingOptions(10, 1, 1000)
                    : new UnityCloudSaveTimingOptions(10, 10, 5000);
                UnityCloudSaveHttpTransport transport = new UnityCloudSaveHttpTransport(dispatcher,
                    new UnityCloudSaveCapacityOptions(), true, timing);
                Uri uri = new Uri("http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port + "/");
                Task<UnityCloudSaveHttpTransport.Response> request = scenario == 2
                    ? transport.GetAsync(uri, "test", "test", 100, TimeSpan.FromMilliseconds(300), caller.Token)
                    : transport.PostAsync(uri, "test", "test", new byte[] { 1 }, caller.Token);
                Stopwatch elapsed = Stopwatch.StartNew();
                TimeSpan? canceledAt = null;
                TimeSpan? receivedAt = null;
                try
                {
                    while ((!request.IsCompleted || !server.IsCompleted) && elapsed.Elapsed.TotalSeconds < 8)
                    {
                        dispatcher.Pump();
                        if (received.Task.IsCompleted && receivedAt == null)
                        {
                            receivedAt = elapsed.Elapsed;
                        }
                        if (scenario == 1 && receivedAt.HasValue && !canceledAt.HasValue &&
                            elapsed.Elapsed - receivedAt.Value > TimeSpan.FromMilliseconds(100))
                        {
                            canceledAt = elapsed.Elapsed;
                            caller.Cancel();
                        }
                        yield return null;
                    }
                    TimeSpan duration = elapsed.Elapsed;
                    caller.Cancel();
                    cleanup.Cancel();
                    listener.Stop();
                    while (!request.IsCompleted && elapsed.Elapsed.TotalSeconds < 12)
                    {
                        dispatcher.Pump();
                        yield return null;
                    }
                    Assert.That(received.Task.IsCompleted, Is.True, "The request must reach the local server.");
                    Assert.That(request.IsCompleted, Is.True, "Native ownership must be drained.");
                    Assert.That(request.GetAwaiter().GetResult().Failure, Is.EqualTo(scenario == 1
                        ? UnityCloudSaveHttpTransport.Error.Canceled : UnityCloudSaveHttpTransport.Error.Timeout));
                    Assert.That(server.IsCompletedSuccessfully, Is.True,
                        "The server must observe connection closure before fixture cleanup.");
                    Assert.That(duration.TotalSeconds, Is.LessThan(4),
                        "A long poll must not extend cancellation or the remaining request deadline.");
                }
                finally
                {
                    caller.Cancel();
                    cleanup.Cancel();
                    listener.Stop();
                    dispatcher.Pump();
                }
            }
        }

        private static async Task ObserveClosureAsync(TcpListener listener,
            TaskCompletionSource<bool> received, CancellationToken cancellationToken)
        {
            using (cancellationToken.Register(listener.Stop))
            using (TcpClient client = await listener.AcceptTcpClientAsync().ConfigureAwait(false))
            using (cancellationToken.Register(client.Close))
            using (NetworkStream stream = client.GetStream())
            {
                byte[] buffer = new byte[1024];
                while (await stream.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false) > 0)
                {
                    received.TrySetResult(true);
                }
            }
        }

        [UnityTest]
        public IEnumerator Get_WhenResponseExceedsLegacyBudget_ReceivesCompleteBytes()
        {
            return ExchangeAsync(false, false);
        }

        [UnityTest]
        public IEnumerator Get_WhenResponseExceedsConfiguredBudget_StopsBoundedDownload()
        {
            return ExchangeAsync(false, true);
        }

        [UnityTest]
        public IEnumerator Post_WhenRequestExceedsLegacyBudget_SendsExactBytes()
        {
            return ExchangeAsync(true, false);
        }

        [Test]
        public void Post_WhenRequestExceedsConfiguredBudget_RejectsBeforeDispatch()
        {
            Dispatcher dispatcher = new Dispatcher();
            UnityCloudSaveHttpTransport transport = new UnityCloudSaveHttpTransport(dispatcher,
                new UnityCloudSaveCapacityOptions(100, 100, 200, 200, 200), true);
            Assert.Throws<PlayerProgressCapacityExceededException>(() => transport.PostAsync(
                new Uri("http://127.0.0.1:12345/"), "test", "test", new byte[201], default));
            Assert.That(dispatcher.Invocations, Is.Zero);
        }

        [Test]
        public async Task Get_WhenAlreadyCanceled_DoesNotCreateUnityRequest()
        {
            Dispatcher dispatcher = new Dispatcher();
            UnityCloudSaveHttpTransport transport = new UnityCloudSaveHttpTransport(dispatcher, true);
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                source.Cancel();
                UnityCloudSaveHttpTransport.Response response = await transport.GetAsync(
                    new Uri("http://127.0.0.1:12345/"), "test", "test", 100,
                    TimeSpan.FromSeconds(5), source.Token);
                Assert.That(response.Failure, Is.EqualTo(UnityCloudSaveHttpTransport.Error.Canceled));
                Assert.That(dispatcher.Invocations, Is.Zero);
            }
        }

        private static IEnumerator ExchangeAsync(bool isPost, bool isOversized)
        {
            const int Budget = 512 * 1024;
            byte[] responseBytes = isPost ? Encoding.UTF8.GetBytes("{\"writeLock\":\"next\"}") :
                new byte[Budget + (isOversized ? 1 : 0)];
            byte[] upload = new byte[Budget];
            for (int index = 0; index < upload.Length; index++)
            {
                upload[index] = (byte)(index % 251);
            }
            Dispatcher dispatcher = new Dispatcher();
            TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            using (CancellationTokenSource source = new CancellationTokenSource(TimeSpan.FromSeconds(10)))
            {
                Task<byte[]> server = ServeAsync(listener, responseBytes, source.Token);
                UnityCloudSaveHttpTransport transport = new UnityCloudSaveHttpTransport(dispatcher,
                    new UnityCloudSaveCapacityOptions(), true);
                Uri uri = new Uri("http://127.0.0.1:" + port + "/");
                Task<UnityCloudSaveHttpTransport.Response> request = isPost
                    ? transport.PostAsync(uri, "test-token", "test", upload, source.Token)
                    : transport.GetAsync(uri, "test-token", "test", Budget, TimeSpan.FromSeconds(5), source.Token);
                Stopwatch elapsed = Stopwatch.StartNew();
                try
                {
                    while ((!request.IsCompleted || !server.IsCompleted) && elapsed.Elapsed < TimeSpan.FromSeconds(12))
                    {
                        dispatcher.Pump();
                        yield return null;
                    }
                    Assert.That(request.IsCompleted, Is.True, "The bounded request must terminate.");
                    UnityCloudSaveHttpTransport.Response response = request.GetAwaiter().GetResult();
                    Assert.That(response.Failure, Is.EqualTo(isOversized
                        ? UnityCloudSaveHttpTransport.Error.TooLarge : UnityCloudSaveHttpTransport.Error.None));
                    Assert.That(server.IsCompleted, Is.True, "The local server must release its connection.");
                    if (!isOversized)
                    {
                        Assert.That(response.Bytes, Is.EqualTo(responseBytes));
                        Assert.That(server.GetAwaiter().GetResult(), Is.EqualTo(isPost ? upload : Array.Empty<byte>()));
                    }
                }
                finally
                {
                    source.Cancel();
                    listener.Stop();
                    dispatcher.Pump();
                }
            }
        }

        private static async Task<byte[]> ServeAsync(TcpListener listener, byte[] response,
            CancellationToken cancellationToken)
        {
            using (cancellationToken.Register(listener.Stop))
            using (TcpClient client = await listener.AcceptTcpClientAsync().ConfigureAwait(false))
            using (NetworkStream stream = client.GetStream())
            using (cancellationToken.Register(client.Close))
            {
                StringBuilder headers = new StringBuilder();
                byte[] single = new byte[1];
                while (!headers.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
                {
                    if (headers.Length >= 16384 || await stream.ReadAsync(single, 0, 1, cancellationToken) != 1)
                    {
                        throw new IOException("Incomplete local request headers.");
                    }
                    headers.Append((char)single[0]);
                }
                int length = 0;
                foreach (string header in headers.ToString().Split(new[] { "\r\n" }, StringSplitOptions.None))
                {
                    if (header.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                    {
                        length = int.Parse(header.Substring("Content-Length:".Length).Trim());
                    }
                }
                if (length < 0 || length > 1024 * 1024)
                {
                    throw new IOException("Local request exceeds the fixture budget.");
                }
                byte[] body = new byte[length];
                int read = 0;
                while (read < body.Length)
                {
                    int count = await stream.ReadAsync(body, read, body.Length - read, cancellationToken);
                    if (count == 0)
                    {
                        throw new IOException("Incomplete local request body.");
                    }
                    read += count;
                }
                byte[] prefix = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: " + response.Length +
                    "\r\nContent-Type: application/json\r\nConnection: close\r\n\r\n");
                await stream.WriteAsync(prefix, 0, prefix.Length, cancellationToken);
                await stream.WriteAsync(response, 0, response.Length, cancellationToken);
                return body;
            }
        }

        // The coroutine pumps this queue on the Editor thread; worker continuations never touch Unity objects.
        private sealed class Dispatcher : IMainThreadDispatcher
        {
            private readonly int _threadId = Thread.CurrentThread.ManagedThreadId;
            private readonly ConcurrentQueue<Action> _pending = new ConcurrentQueue<Action>();
            internal int Invocations { get; private set; }
            public bool IsMainThread => Thread.CurrentThread.ManagedThreadId == _threadId;
            public bool TryPost(Action action)
            {
                _pending.Enqueue(action);
                return true;
            }
            public void Post(Action action) => _pending.Enqueue(action);
            public Task InvokeAsync(Action action, CancellationToken cancellationToken = default)
                => InvokeAsync(() => { action(); return true; }, cancellationToken);
            public Task<T> InvokeAsync<T>(Func<T> action, CancellationToken cancellationToken = default)
            {
                TaskCompletionSource<T> completion = new TaskCompletionSource<T>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                Action run = () =>
                {
                    try
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        Invocations++;
                        completion.SetResult(action());
                    }
                    catch (Exception exception)
                    {
                        completion.SetException(exception);
                    }
                };
                if (IsMainThread)
                {
                    run();
                }
                else
                {
                    _pending.Enqueue(run);
                }
                return completion.Task;
            }
            internal void Pump()
            {
                Assert.That(IsMainThread, Is.True);
                while (_pending.TryDequeue(out Action action))
                {
                    action();
                }
            }
        }
    }
}
