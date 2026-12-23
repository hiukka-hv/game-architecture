using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent.IAP;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.RemoteConfig;

namespace Game.Tests.Persistent.IAP
{
    public sealed class IAPServerPurchaseReporterTests
    {
        private const string Endpoint = "https://purchases.example.test/google";

        [TestCase(true, 200, "{\"valid\":true}", IAPPurchaseReportOutcome.Sent)]
        [TestCase(true, 200, "{\"valid\":false,\"error\":\"bad\"}", IAPPurchaseReportOutcome.Discard)]
        [TestCase(true, 200, "not json", IAPPurchaseReportOutcome.Discard)]
        [TestCase(true, 400, "", IAPPurchaseReportOutcome.Discard)]
        [TestCase(true, 429, "", IAPPurchaseReportOutcome.RetryLater)]
        [TestCase(true, 503, "", IAPPurchaseReportOutcome.RetryLater)]
        [TestCase(false, 0, "", IAPPurchaseReportOutcome.RetryLater)]
        public async Task Report_MapsTheServerAnswer(bool connected, long status, string body,
            IAPPurchaseReportOutcome expected)
        {
            var transport = new FakeTransport(new IAPServerResponse(connected, status, body));

            IAPPurchaseReportOutcome outcome = await Reporter(transport).ReportAsync(Report(), CancellationToken.None);

            Assert.That(outcome, Is.EqualTo(expected));
            Assert.That(transport.Urls, Is.EqualTo(new[] { Endpoint }));
            Assert.That(transport.ApiKeys, Is.EqualTo(new[] { "key" }));
        }

        [Test]
        public async Task Report_WithoutTheAdjustId_WaitsWithoutSending()
        {
            var transport = new FakeTransport(new IAPServerResponse(true, 200, "{\"valid\":true}"));

            IAPPurchaseReportOutcome outcome =
                await Reporter(transport, adid: string.Empty).ReportAsync(Report(), CancellationToken.None);

            Assert.That(outcome, Is.EqualTo(IAPPurchaseReportOutcome.RetryLater));
            Assert.That(transport.Urls, Is.Empty);
        }

        [Test]
        public async Task Report_WhenTurnedOffOrWithoutReceipt_SendsNothing()
        {
            var transport = new FakeTransport(new IAPServerResponse(true, 200, "{\"valid\":true}"));
            IAPPurchaseReport simulated = Report();
            simulated.Receipt = string.Empty;

            Assert.That(await Reporter(transport, enabled: false).ReportAsync(Report(), CancellationToken.None),
                Is.EqualTo(IAPPurchaseReportOutcome.Discard));
            Assert.That(await Reporter(transport).ReportAsync(simulated, CancellationToken.None),
                Is.EqualTo(IAPPurchaseReportOutcome.Discard));
            Assert.That(transport.Urls, Is.Empty);
        }

        [Test]
        public void Format_GooglePlay_SendsReceiptAndIdsWithAdvertisingIdFallback()
        {
            var format = new IAPServerReceiptFormat(appStore: false, test: true);

            Body body = JsonUtility.FromJson<Body>(format.CreateRequest(Report(), new IAPDeviceIds("dev", "", "ad")));

            Assert.That(body.Receipt, Is.EqualTo("receipt"));
            Assert.That(body.test, Is.True);
            Assert.That(body.adid, Is.EqualTo("ad"));
            Assert.That(body.deviceId, Is.EqualTo("dev"));
            Assert.That(body.gpsAdId, Is.EqualTo("dev"), "Without an advertising id the device id is sent.");
            Assert.That(body.PurchasePrice, Is.Zero, "Google Play requests carry no price.");
        }

        [Test]
        public void Format_AppStore_AddsPriceAndAppleIds()
        {
            var format = new IAPServerReceiptFormat(appStore: true, test: false);

            Body body = JsonUtility.FromJson<Body>(
                format.CreateRequest(Report(), new IAPDeviceIds("dev", "vendor", "ad", "idfa")));

            Assert.That(body.PurchasePrice, Is.EqualTo(1.99d));
            Assert.That(body.CurrencyCode, Is.EqualTo("EUR"));
            Assert.That(body.idfa, Is.EqualTo("idfa"));
            Assert.That(body.idfv, Is.EqualTo("vendor"));
            Assert.That(body.test, Is.False);
        }

        [Test]
        public void ReadSettings_OneAddressGetsEachStoresPath_AndRemoteValuesWin()
        {
            var factory = IAPServerPurchaseReporterFactory.Create(true, "https://field:3009/", "iap_server_check",
                "iap_endpoint");
            try
            {
                var values = new Dictionary<string, RemoteConfigValue>
                {
                    ["iap_server_check"] = RemoteConfigValue.FromBoolean(false),
                    ["iap_endpoint"] = RemoteConfigValue.FromString("https://remote"),
                };

                IAPServerReportSettings remote = factory.ReadSettings(values.TryGetValue, appStore: false);

                Assert.That(remote.Enabled, Is.False);
                Assert.That(remote.Endpoint, Is.EqualTo("https://remote/api/validateGooglePlayReceipt"));
                Assert.That(factory.ReadSettings(values.TryGetValue, appStore: true).Endpoint,
                    Is.EqualTo("https://remote/api/validateAppStoreReceipt"));
                Assert.That(factory.ReadSettings(null, appStore: false).Endpoint,
                    Is.EqualTo("https://field:3009/api/validateGooglePlayReceipt"));
                Assert.That(factory.ReadSettings(null, appStore: true).Enabled, Is.True);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(factory);
            }
        }

        [Test]
        public void ReadSettings_NoAddressGivesNoEndpoint()
        {
            var factory = IAPServerPurchaseReporterFactory.Create(true, string.Empty);
            try
            {
                Assert.That(factory.ReadSettings(null, appStore: false).Endpoint, Is.Empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(factory);
            }
        }

        [Test]
        public async Task ReadCurrentSettings_IsPendingUntilRemoteConfigHasValues()
        {
            var factory = IAPServerPurchaseReporterFactory.Create(true, string.Empty, "iap_server_check",
                "iap_endpoint");
            using IApplication withSource = RemoteConfigApplication(new EmptySource());
            using IApplication withoutSource = RemoteConfigApplication(null);
            try
            {
                var remote = withSource.Services.GetRequiredService<IRemoteConfigService>();
                Assert.That(factory.ReadCurrentSettings(remote, false).IsPending, Is.True);

                await remote.RefreshAsync();
                Assert.That(factory.ReadCurrentSettings(remote, false).IsPending, Is.False);

                Assert.That(factory.ReadCurrentSettings(
                    withoutSource.Services.GetRequiredService<IRemoteConfigService>(), false).IsPending, Is.False);
                Assert.That(factory.ReadCurrentSettings(null, false).IsPending, Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(factory);
            }
        }

        [TestCase(true, IAPPurchaseReportOutcome.RetryLater)]
        [TestCase(false, IAPPurchaseReportOutcome.Discard)]
        public async Task Report_WithoutAnAddress_WaitsOnlyWhileSettingsArePending(bool isPending,
            IAPPurchaseReportOutcome expected)
        {
            var reporter = new IAPServerPurchaseReporter(
                () => new IAPServerReportSettings(true, string.Empty, "x-api-key", "key", isPending),
                () => new FixedIds("ad"), new IAPServerReceiptFormat(false, true), new FakeTransport(default),
                TimeSpan.FromSeconds(5), new NoopLog());

            Assert.That(await reporter.ReportAsync(Report(), CancellationToken.None), Is.EqualTo(expected));
        }

        private static IApplication RemoteConfigApplication(IRemoteConfigSource source)
        {
            var builder = new ApplicationBuilder();
            builder.Modules.Add(new RemoteConfigModule(new Dictionary<string, RemoteConfigValue>(), "remote-config",
                source, null, false));
            return builder.Build();
        }

        private sealed class EmptySource : IRemoteConfigSource
        {
            public Task<RemoteConfigPayload> FetchAsync(CancellationToken cancellationToken = default) =>
                Task.FromResult(new RemoteConfigPayload(new Dictionary<string, RemoteConfigValue>(),
                    DateTimeOffset.UtcNow));
        }

        private static IAPServerPurchaseReporter Reporter(FakeTransport transport, bool enabled = true,
            string adid = "ad")
        {
            return new IAPServerPurchaseReporter(
                () => new IAPServerReportSettings(enabled, Endpoint, "x-api-key", "key"),
                () => new FixedIds(adid),
                new IAPServerReceiptFormat(false, true),
                transport,
                TimeSpan.FromSeconds(5),
                new NoopLog());
        }

        private static IAPPurchaseReport Report()
        {
            return new IAPPurchaseReport
            {
                OrderId = "order-1",
                TransactionId = "tx-1",
                ProductId = "coins",
                Platform = "google",
                Receipt = "receipt",
                Price = 1.99d,
                CurrencyCode = "EUR",
            };
        }

        [Serializable]
        private sealed class Body
        {
            public string Receipt;
            public double PurchasePrice;
            public string CurrencyCode;
            public bool test;
            public string adid;
            public string deviceId;
            public string gpsAdId;
            public string idfa;
            public string idfv;
        }

        private sealed class FakeTransport : IIAPServerTransport
        {
            private readonly IAPServerResponse _response;

            public FakeTransport(IAPServerResponse response) => _response = response;

            public List<string> Urls { get; } = new List<string>();
            public List<string> ApiKeys { get; } = new List<string>();

            public Task<IAPServerResponse> PostJsonAsync(string url, string json, string apiKeyHeader, string apiKey,
                TimeSpan timeout, CancellationToken cancellationToken)
            {
                Urls.Add(url);
                ApiKeys.Add(apiKey);
                return Task.FromResult(_response);
            }
        }

        private sealed class FixedIds : IIAPDeviceIdSource
        {
            private readonly string _adid;

            public FixedIds(string adid) => _adid = adid;

            public Task<IAPDeviceIds> GetAsync(CancellationToken cancellationToken) =>
                Task.FromResult(new IAPDeviceIds("dev", "", _adid, "gaid"));
        }

        private sealed class NoopLog : ILogService
        {
            public ILogService ForSource(string source) => this;

            public bool IsEnabled(LogLevel level) => true;

            public void Log(LogLevel level, string message)
            {
            }

            public void Log(LogLevel level, string message, Exception exception)
            {
            }
        }
    }
}
