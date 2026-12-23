using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Logging;

namespace Game.Persistent.IAP
{
    /// <summary>Where and whether purchases go to the server, read again for every report.</summary>
    public readonly struct IAPServerReportSettings
    {
        /// <param name="isPending">Remote Config, which may still change these settings, has not answered yet.</param>
        public IAPServerReportSettings(bool enabled, string endpoint, string apiKeyHeader, string apiKey,
            bool isPending = false)
        {
            IsPending = isPending;
            Enabled = enabled;
            Endpoint = endpoint ?? string.Empty;
            ApiKeyHeader = apiKeyHeader ?? string.Empty;
            ApiKey = apiKey ?? string.Empty;
        }

        public bool Enabled { get; }
        public string Endpoint { get; }
        public string ApiKeyHeader { get; }
        public string ApiKey { get; }
        public bool IsPending { get; }
    }

    /// <summary>Builds the request body and reads the answer of one server contract.</summary>
    public interface IIAPServerReportFormat
    {
        string CreateRequest(IAPPurchaseReport report, IAPDeviceIds ids);

        /// <summary>
        /// The device id the server requires that is still missing, such as the Adjust id right after install;
        /// null when the request can be sent. A report waiting for one is sent again later.
        /// </summary>
        string MissingIdOf(IAPDeviceIds ids);

        /// <summary>The outcome of a 2xx answer, and the server's reason when it refused the purchase.</summary>
        IAPPurchaseReportOutcome ReadResponse(string body, out string error);
    }

    /// <summary>
    /// Posts each purchase to the game's server after it was granted, with the store receipt and the device ids,
    /// and reads whether the server accepted it. Never blocks a purchase. Connection problems, timeouts and 5xx,
    /// 408 and 429 answers are sent again later, and so is a purchase the settings do not send while Remote Config
    /// may still change them; other refusals leave the queue with a warning. The API key and the
    /// endpoint are never logged. Runs on the main thread, one report at a time (the report queue serializes it).
    /// </summary>
    public sealed class IAPServerPurchaseReporter : IIAPPurchaseReporter
    {
        private readonly Func<IAPServerReportSettings> _settings;
        private readonly Func<IIAPDeviceIdSource> _ids;
        private readonly IIAPServerReportFormat _format;
        private readonly IIAPServerTransport _transport;
        private readonly TimeSpan _timeout;
        private readonly ILogService _logging;

        public IAPServerPurchaseReporter(Func<IAPServerReportSettings> settings, Func<IIAPDeviceIdSource> ids,
            IIAPServerReportFormat format, IIAPServerTransport transport, TimeSpan timeout, ILogService logging)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _ids = ids ?? throw new ArgumentNullException(nameof(ids));
            _format = format ?? throw new ArgumentNullException(nameof(format));
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _timeout = timeout;
            _logging = logging?.For<IAPServerPurchaseReporter>() ?? throw new ArgumentNullException(nameof(logging));
        }

        public async Task<IAPPurchaseReportOutcome> ReportAsync(IAPPurchaseReport report,
            CancellationToken cancellationToken)
        {
            if (report == null)
            {
                throw new ArgumentNullException(nameof(report));
            }

            cancellationToken.ThrowIfCancellationRequested();
            IAPServerReportSettings settings = _settings();
            if (settings.IsPending && (!settings.Enabled || string.IsNullOrWhiteSpace(settings.Endpoint)))
            {
                _logging.Information($"Purchase {report.OrderId} waits for Remote Config before it is sent.");
                return IAPPurchaseReportOutcome.RetryLater;
            }

            if (!settings.Enabled)
            {
                return IAPPurchaseReportOutcome.Discard;
            }

            if (string.IsNullOrWhiteSpace(settings.Endpoint))
            {
                _logging.Warning($"Purchase {report.OrderId} was not sent: the purchase server has no endpoint.");
                return IAPPurchaseReportOutcome.Discard;
            }

            if (string.IsNullOrEmpty(report.Receipt) && string.IsNullOrEmpty(report.AppleJwsRepresentation))
            {
                _logging.Information($"Purchase {report.OrderId} has no store receipt (such as a simulated " +
                    "purchase); it was not sent.");
                return IAPPurchaseReportOutcome.Discard;
            }

            IAPDeviceIds ids = await _ids().GetAsync(cancellationToken);
            string missing = _format.MissingIdOf(ids);
            if (missing != null)
            {
                _logging.Information($"Purchase {report.OrderId} waits for the {missing} before it is sent.");
                return IAPPurchaseReportOutcome.RetryLater;
            }

            IAPServerResponse response = await _transport.PostJsonAsync(settings.Endpoint.Trim(),
                _format.CreateRequest(report, ids), settings.ApiKeyHeader, settings.ApiKey, _timeout,
                cancellationToken);
            return Read(report, response);
        }

        private IAPPurchaseReportOutcome Read(IAPPurchaseReport report, IAPServerResponse response)
        {
            long status = response.StatusCode;
            if (!response.Connected || status == 0 || status >= 500 || status == 408 || status == 429)
            {
                return IAPPurchaseReportOutcome.RetryLater;
            }

            if (status < 200 || status >= 300)
            {
                _logging.Warning($"The purchase server refused purchase {report.OrderId} (HTTP {status}): " +
                    Excerpt(response.Body));
                return IAPPurchaseReportOutcome.Discard;
            }

            IAPPurchaseReportOutcome outcome = _format.ReadResponse(response.Body, out string error);
            if (outcome == IAPPurchaseReportOutcome.Discard)
            {
                _logging.Warning($"The purchase server did not accept purchase {report.OrderId}: {error}");
            }

            return outcome;
        }

        // The server's answer, cut short for the log; it holds the reason, never the API key or the endpoint.
        private static string Excerpt(string body)
        {
            const int Limit = 300;
            if (string.IsNullOrWhiteSpace(body))
            {
                return "no answer body";
            }

            string text = body.Trim();
            return text.Length <= Limit ? text : text.Substring(0, Limit) + "…";
        }
    }
}
