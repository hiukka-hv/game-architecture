using System.Net.Http.Headers;
using System.Text;
using Newtonsoft.Json.Linq;

namespace Game.Server.PlayerProgress
{
    public sealed class CloudSaveLookupTransport
    {
        public const string ServiceHost = "cloud-save.services.api.unity.com";
        private readonly HttpClient _client;

        public CloudSaveLookupTransport(HttpClient client)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
        }

        public async Task<JObject> GetAsync(string path, string serviceToken, int maximumBytes,
            TimeSpan timeout, CancellationToken cancellationToken)
        {
            if (!path.StartsWith("/v1/data/projects/", StringComparison.Ordinal) || path.Contains('#') ||
                path.Contains('\r') || path.Contains('\n') || maximumBytes <= 0 || timeout <= TimeSpan.Zero ||
                string.IsNullOrEmpty(serviceToken) || serviceToken.Any(c => c < 33 || c > 126))
            {
                throw new ArgumentException("Invalid Cloud Save request.");
            }
            using CancellationTokenSource deadline =
                CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(timeout);
            using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get,
                new Uri("https://" + ServiceHost + path));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", serviceToken);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            try
            {
                using HttpResponseMessage response = await _client.SendAsync(request,
                    HttpCompletionOption.ResponseHeadersRead, deadline.Token).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > maximumBytes)
                {
                    throw new InvalidOperationException("Cloud Save request failed or exceeded capacity.");
                }
                using Stream stream = await response.Content.ReadAsStreamAsync(deadline.Token).ConfigureAwait(false);
                using MemoryStream bytes = new MemoryStream();
                byte[] buffer = new byte[Math.Min(maximumBytes, 8192)];
                while (true)
                {
                    int count = await stream.ReadAsync(buffer.AsMemory(), deadline.Token).ConfigureAwait(false);
                    if (count == 0)
                    {
                        break;
                    }
                    if (bytes.Length + count > maximumBytes)
                    {
                        throw new InvalidOperationException("Cloud Save response exceeded capacity.");
                    }
                    bytes.Write(buffer, 0, count);
                }
                return JObject.Parse(new UTF8Encoding(false, true).GetString(bytes.ToArray()));
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                // HTTP exceptions may include authorization headers or provider response bodies.
                throw new InvalidOperationException("Cloud Save lookup transport failed.");
            }
        }
    }
}
