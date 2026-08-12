using System;

namespace UnityArchitect.Platforms.Unity.Network
{
    public sealed class UnityConnectivityProbeOptions
    {
        public Uri Endpoint { get; }
        public TimeSpan Timeout { get; }
        public long ExpectedStatusCode { get; }

        public UnityConnectivityProbeOptions(
            Uri endpoint,
            TimeSpan timeout,
            long expectedStatusCode = 204L)
        {
            if (endpoint == null)
            {
                throw new ArgumentNullException(nameof(endpoint));
            }

            if (!endpoint.IsAbsoluteUri ||
                (endpoint.Scheme != Uri.UriSchemeHttp &&
                    endpoint.Scheme != Uri.UriSchemeHttps))
            {
                throw new ArgumentException(
                    "Connectivity endpoint must be an absolute HTTP or HTTPS URI.",
                    nameof(endpoint));
            }

            if (timeout <= TimeSpan.Zero ||
                timeout.TotalSeconds > int.MaxValue)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(timeout),
                    "Connectivity timeout must be greater than zero and fit Unity's timeout range.");
            }

            if (expectedStatusCode < 100L ||
                expectedStatusCode > 599L)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(expectedStatusCode),
                    "Expected HTTP status code must be between 100 and 599.");
            }

            Endpoint = endpoint;
            Timeout = timeout;
            ExpectedStatusCode = expectedStatusCode;
        }

        internal int GetTimeoutSeconds()
        {
            return Math.Max(
                1,
                (int)Math.Ceiling(Timeout.TotalSeconds));
        }
    }
}
