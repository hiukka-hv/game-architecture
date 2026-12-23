using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent.IAP;
using Game.Tests.Rewards;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Save;

namespace Game.Tests.Persistent.IAP
{
    [Timeout(5000)]
    public sealed class IAPPurchaseReportQueueTests
    {
        private const string SaveKey = "iap_reports";

        private readonly List<IApplication> _applications = new List<IApplication>();
        private RewardServiceTests.MemoryStorage _storage;
        private TestReporter _reporter;

        // NUnit shares one fixture instance between tests: every test starts from an empty save.
        [SetUp]
        public void SetUp()
        {
            _storage = new RewardServiceTests.MemoryStorage();
            _reporter = new TestReporter();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (IApplication application in _applications)
            {
                application.Dispose();
            }

            _applications.Clear();
        }

        [Test]
        public async Task Flush_SendsInOrderAndEmptiesTheQueue()
        {
            IAPPurchaseReportQueue queue = Queue();
            await queue.EnqueueAsync(Report("order-1"));
            await queue.EnqueueAsync(Report("order-2"));

            int left = await queue.FlushAsync();

            Assert.That(left, Is.Zero);
            Assert.That(_reporter.Sent, Is.EqualTo(new[] { "order-1", "order-2" }));
        }

        [Test]
        public async Task Flush_KeepsAReportToRetryLaterForTheNextSession()
        {
            IAPPurchaseReportQueue queue = Queue();
            await queue.EnqueueAsync(Report("order-1"));
            await queue.EnqueueAsync(Report("order-2"));
            _reporter.Outcomes.Enqueue(IAPPurchaseReportOutcome.Sent);
            _reporter.Outcomes.Enqueue(IAPPurchaseReportOutcome.RetryLater);

            await queue.FlushAsync();
            _reporter.Sent.Clear();
            int left = await Queue().FlushAsync();

            Assert.That(left, Is.Zero);
            Assert.That(_reporter.Sent, Is.EqualTo(new[] { "order-2" }));
        }

        [Test]
        public async Task Flush_WhenOneReportFails_SendsTheOthersAndPutsItLastNextTime()
        {
            IAPPurchaseReportQueue queue = Queue();
            await queue.EnqueueAsync(Report("order-1"));
            await queue.EnqueueAsync(Report("order-2"));
            _reporter.Outcomes.Enqueue(IAPPurchaseReportOutcome.RetryLater);

            Assert.That(await queue.FlushAsync(), Is.EqualTo(1));
            Assert.That(_reporter.Sent, Is.EqualTo(new[] { "order-2" }));

            await queue.EnqueueAsync(Report("order-3"));
            Assert.That(await queue.FlushAsync(), Is.Zero);
            Assert.That(_reporter.Sent, Is.EqualTo(new[] { "order-2", "order-3", "order-1" }));
        }

        [Test]
        public async Task Flush_StopsAfterFailuresInARowAndTellsReportsAreLeft()
        {
            IAPPurchaseReportQueue queue = Queue();
            for (int i = 0; i < IAPPurchaseReportQueue.MaxFailuresInARow + 2; i++)
            {
                await queue.EnqueueAsync(Report("order-" + i));
            }

            int told = 0;
            queue.ReportsLeft += () => told++;
            _reporter.Throw = true;

            await queue.FlushAsync();

            Assert.That(_reporter.Calls, Is.EqualTo(IAPPurchaseReportQueue.MaxFailuresInARow));
            Assert.That(told, Is.EqualTo(1));
        }

        [Test]
        public async Task Flush_WhenTheReporterThrows_KeepsTheReport()
        {
            IAPPurchaseReportQueue queue = Queue();
            await queue.EnqueueAsync(Report("order-1"));
            _reporter.Throw = true;

            int left = await queue.FlushAsync();

            Assert.That(left, Is.EqualTo(1));
        }

        [Test]
        public async Task Enqueue_TheSameOrderTwice_QueuesItOnce()
        {
            IAPPurchaseReportQueue queue = Queue();

            await queue.EnqueueAsync(Report("order-1"));
            await queue.EnqueueAsync(Report("order-1"));

            Assert.That(queue.Count, Is.EqualTo(1));
        }

        [Test]
        public async Task Enqueue_PastCapacity_DropsTheOldest()
        {
            IAPPurchaseReportQueue queue = Queue();

            for (int i = 0; i <= IAPPurchaseReportQueue.Capacity; i++)
            {
                await queue.EnqueueAsync(Report("order-" + i));
            }

            await queue.FlushAsync();
            Assert.That(_reporter.Sent, Has.Count.EqualTo(IAPPurchaseReportQueue.Capacity));
            Assert.That(_reporter.Sent, Has.No.Member("order-0"));
        }

        [Test]
        public async Task ReportingProcessor_QueuesNewFulfilledPurchasesWithTheStorePrice()
        {
            IAPPurchaseReportQueue queue = Queue();
            _reporter.Outcomes.Enqueue(IAPPurchaseReportOutcome.RetryLater);
            var processor = new ReportingIAPPurchaseProcessor(
                new FixedProcessor(IAPPurchaseProcessingResult.Fulfilled()),
                queue, () => Snapshot("coins", 1.99m), new NoopLog());

            await processor.ProcessAsync(IAPPackTestWorld.Order("order-1", "coins"));
            await processor.ProcessAsync(IAPPackTestWorld.Order("order-2", "coins", isRestored: true));
            _reporter.Outcomes.Clear();
            await queue.FlushAsync();

            Assert.That(_reporter.Reports.Select(report => report.OrderId), Is.EqualTo(new[] { "order-1" }));
            Assert.That(_reporter.Reports.Last().Price, Is.EqualTo(1.99d).Within(0.001d));
            Assert.That(_reporter.Reports.Last().CurrencyCode, Is.EqualTo("USD"));
        }

        [Test]
        public async Task ReportingProcessor_ADeferredPurchase_IsNotReported()
        {
            IAPPurchaseReportQueue queue = Queue();
            var processor = new ReportingIAPPurchaseProcessor(
                new FixedProcessor(IAPPurchaseProcessingResult.Deferred()),
                queue, () => null, new NoopLog());

            IAPPurchaseProcessingResult result =
                await processor.ProcessAsync(IAPPackTestWorld.Order("order-1", "coins"));

            Assert.That(result.Decision, Is.EqualTo(IAPPurchaseProcessingDecision.Deferred));
            Assert.That(queue.Count, Is.Zero);
        }

        // Each queue reads the shared storage, as a new session would.
        private IAPPurchaseReportQueue Queue()
        {
            var builder = new ApplicationBuilder();
            builder.Services.AddSingleton<ISaveStorage>(_storage);
            builder.Services.AddSingleton<ISaveSerializer>(new RewardServiceTests.Serializer());
            builder.Modules.Add(new SaveModule());
            IApplication application = builder.Build();
            _applications.Add(application);
            return new IAPPurchaseReportQueue(application.Services.GetRequiredService<IVersionedSaveService>(),
                SaveKey, _reporter, new NoopLog());
        }

        private static IAPPurchaseReport Report(string orderId) =>
            new IAPPurchaseReport { OrderId = orderId, ProductId = "coins", Receipt = "receipt" };

        private static IAPServiceSnapshot Snapshot(string productId, decimal price) =>
            new IAPServiceSnapshot(IAPServiceState.Ready, new[]
            {
                new IAPProductSnapshot(productId, IAPProductType.Consumable, IAPProductAvailability.Available,
                    "Coins", "Coins", "$1.99", price, "USD")
            }, true, 0, null);

        private sealed class TestReporter : IIAPPurchaseReporter
        {
            public readonly List<string> Sent = new List<string>();
            public readonly List<IAPPurchaseReport> Reports = new List<IAPPurchaseReport>();
            public readonly Queue<IAPPurchaseReportOutcome> Outcomes = new Queue<IAPPurchaseReportOutcome>();
            public bool Throw;
            public int Calls;

            public Task<IAPPurchaseReportOutcome> ReportAsync(IAPPurchaseReport report,
                CancellationToken cancellationToken)
            {
                Calls++;
                if (Throw)
                {
                    throw new InvalidOperationException("Backend unreachable.");
                }

                IAPPurchaseReportOutcome outcome =
                    Outcomes.Count > 0 ? Outcomes.Dequeue() : IAPPurchaseReportOutcome.Sent;
                if (outcome == IAPPurchaseReportOutcome.Sent)
                {
                    Sent.Add(report.OrderId);
                    Reports.Add(report);
                }

                return Task.FromResult(outcome);
            }
        }

        private sealed class FixedProcessor : IIAPPurchaseProcessor
        {
            private readonly IAPPurchaseProcessingResult _result;

            public FixedProcessor(IAPPurchaseProcessingResult result) => _result = result;

            public Task<IAPPurchaseProcessingResult> ProcessAsync(IAPPurchaseOrder order,
                CancellationToken cancellationToken = default) => Task.FromResult(_result);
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
