using System.Net;
using System.Net.Http.Headers;
using Game.Server.PlayerProgress;
using NUnit.Framework;

namespace Game.Server.Tests
{
    public sealed class CloudSaveLookupTransportTests
    {
        [Test]
        public async Task GetAsync_WhenCalled_UsesReadOnlyAuthenticatedRequest()
        {
            using HttpClient client = new HttpClient(new Handler(request =>
            {
                Assert.That(request.Method, Is.EqualTo(HttpMethod.Get));
                Assert.That(request.RequestUri!.Host, Is.EqualTo(CloudSaveLookupTransport.ServiceHost));
                Assert.That(request.Headers.Authorization,
                    Is.EqualTo(new AuthenticationHeaderValue("Bearer", "token")));
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"results\":[]}") };
            }));
            CloudSaveLookupTransport transport = new CloudSaveLookupTransport(client);
            Assert.That(await transport.GetAsync("/v1/data/projects/test/players/source/keys", "token", 100,
                TimeSpan.FromSeconds(1), default), Is.Not.Null);
        }

        [TestCase(HttpStatusCode.Redirect)]
        [TestCase(HttpStatusCode.Unauthorized)]
        public void GetAsync_WhenHttpFails_DoesNotExposeProviderBody(HttpStatusCode status)
        {
            using HttpClient client = new HttpClient(new Handler(_ =>
                new HttpResponseMessage(status) { Content = new StringContent("credential-secret") }));
            CloudSaveLookupTransport transport = new CloudSaveLookupTransport(client);
            Exception? error = Assert.ThrowsAsync<InvalidOperationException>(() => transport.GetAsync(
                "/v1/data/projects/test/players/source/keys", "token", 100, TimeSpan.FromSeconds(1), default));
            Assert.That(error!.ToString(), Does.Not.Contain("credential-secret"));
        }

        [Test]
        public void GetAsync_WhenStreamExceedsBudget_RejectsResponse()
        {
            using HttpClient client = new HttpClient(new Handler(_ =>
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(new MemoryStream(new byte[128]))
                }));
            CloudSaveLookupTransport transport = new CloudSaveLookupTransport(client);
            Assert.ThrowsAsync<InvalidOperationException>(() => transport.GetAsync(
                "/v1/data/projects/test/players/source/keys", "token", 10, TimeSpan.FromSeconds(1), default));
        }

        [Test]
        public void GetAsync_WhenPreCanceled_DoesNotSendRequest()
        {
            using HttpClient client = new HttpClient(new Handler(_ => throw new AssertionException("Must not send.")));
            using CancellationTokenSource cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            CloudSaveLookupTransport transport = new CloudSaveLookupTransport(client);
            Assert.CatchAsync<OperationCanceledException>(() => transport.GetAsync(
                "/v1/data/projects/test/players/source/keys", "token", 100,
                TimeSpan.FromSeconds(1), cancellation.Token));
        }

        private sealed class Handler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, HttpResponseMessage> _send;

            internal Handler(Func<HttpRequestMessage, HttpResponseMessage> send)
            {
                _send = send;
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(_send(request));
            }
        }
    }
}
