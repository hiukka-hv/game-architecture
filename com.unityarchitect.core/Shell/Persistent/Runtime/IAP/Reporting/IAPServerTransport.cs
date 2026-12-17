using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine.Networking;

namespace Game.Persistent.IAP
{
    /// <summary>What the purchase server answered; <see cref="Connected"/> is false when no answer arrived.</summary>
    public readonly struct IAPServerResponse
    {
        public IAPServerResponse(bool connected, long statusCode, string body)
        {
            Connected = connected;
            StatusCode = statusCode;
            Body = body ?? string.Empty;
        }

        public bool Connected { get; }
        public long StatusCode { get; }
        public string Body { get; }
    }

    /// <summary>Posts one JSON request to the purchase server. Replaced in tests.</summary>
    public interface IIAPServerTransport
    {
        Task<IAPServerResponse> PostJsonAsync(string url, string json, string apiKeyHeader, string apiKey,
            TimeSpan timeout, CancellationToken cancellationToken);
    }

    /// <summary>Posts with <see cref="UnityWebRequest"/>; main thread, one request per call.</summary>
    public sealed class UnityWebRequestIAPServerTransport : IIAPServerTransport
    {
        public async Task<IAPServerResponse> PostJsonAsync(string url, string json, string apiKeyHeader,
            string apiKey, TimeSpan timeout, CancellationToken cancellationToken)
        {
            using (var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.timeout = Math.Max(1, (int)Math.Ceiling(timeout.TotalSeconds));
                request.SetRequestHeader("Content-Type", "application/json");
                if (!string.IsNullOrEmpty(apiKey) && !string.IsNullOrEmpty(apiKeyHeader))
                {
                    request.SetRequestHeader(apiKeyHeader, apiKey);
                }

                try
                {
                    await request.SendWebRequest().WithCancellation(cancellationToken);
                }
                catch (UnityWebRequestException)
                {
                    // The result below says whether it was a connection or an HTTP error.
                }

                bool connected = request.result != UnityWebRequest.Result.ConnectionError &&
                                 request.result != UnityWebRequest.Result.InProgress;
                return new IAPServerResponse(connected, request.responseCode, request.downloadHandler?.text);
            }
        }
    }
}
