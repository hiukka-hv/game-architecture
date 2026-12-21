using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace UnityArchitect.Platforms.Unity.AppLovinMAX.Tests
{
    public sealed class AppLovinMaxRuntimeTests
    {
        private int _starts;
        private string[] _lastAdUnitIds;

        [SetUp]
        public void SetUp()
        {
            AppLovinMaxRuntime.ResetForTests();
            _starts = 0;
            _lastAdUnitIds = null;
            AppLovinMaxRuntime.IsSdkInitialized = () => false;
            AppLovinMaxRuntime.StartSdkInitialization = ids =>
            {
                _starts++;
                _lastAdUnitIds = ids;
            };
        }

        [TearDown]
        public void TearDown() => AppLovinMaxRuntime.ResetForTests();

        [Test]
        public async Task ConcurrentCallers_ShareOneStart_AndOneConfiguration()
        {
            var configuration = new MaxSdkBase.SdkConfiguration();
            var ids = new List<string> { "unit-a", "unit-b" };

            Task<MaxSdkBase.SdkConfiguration> first = AppLovinMaxRuntime.InitializeAsync(ids);
            Task<MaxSdkBase.SdkConfiguration> second = AppLovinMaxRuntime.InitializeAsync(ids);
            ids[0] = "changed";
            AppLovinMaxRuntime.HandleSdkInitialized(configuration);

            Assert.That(await first, Is.SameAs(configuration));
            Assert.That(await second, Is.SameAs(configuration));
            Assert.That(_starts, Is.EqualTo(1));
            Assert.That(_lastAdUnitIds, Is.EqualTo(new[] { "unit-a", "unit-b" }));
        }

        [Test]
        public async Task AlreadyInitializedSdk_ReturnsConfigurationWithoutStarting()
        {
            var configuration = new MaxSdkBase.SdkConfiguration();
            AppLovinMaxRuntime.IsSdkInitialized = () => true;
            AppLovinMaxRuntime.GetSdkConfiguration = () => configuration;

            Assert.That(await AppLovinMaxRuntime.InitializeAsync(), Is.SameAs(configuration));
            Assert.That(_starts, Is.Zero);
        }

        [Test]
        public async Task StartFailure_ReachesCaller_AndCanBeRetried()
        {
            AppLovinMaxRuntime.StartSdkInitialization = _ =>
            {
                _starts++;
                throw new InvalidOperationException("bad key");
            };

            Assert.That(await CaptureAsync(AppLovinMaxRuntime.InitializeAsync()), Is.InstanceOf<InvalidOperationException>());

            AppLovinMaxRuntime.StartSdkInitialization = _ => _starts++;
            var configuration = new MaxSdkBase.SdkConfiguration();
            Task<MaxSdkBase.SdkConfiguration> retry = AppLovinMaxRuntime.InitializeAsync();
            AppLovinMaxRuntime.HandleSdkInitialized(configuration);

            Assert.That(await retry, Is.SameAs(configuration));
            Assert.That(_starts, Is.EqualTo(2));
        }

        [Test]
        public async Task CancelledCaller_DoesNotCancelTheSharedStart()
        {
            using var cancellation = new CancellationTokenSource();
            Task<MaxSdkBase.SdkConfiguration> owner = AppLovinMaxRuntime.InitializeAsync(null, cancellation.Token);
            cancellation.Cancel();

            Assert.That(await CaptureAsync(owner), Is.InstanceOf<OperationCanceledException>());

            var configuration = new MaxSdkBase.SdkConfiguration();
            Task<MaxSdkBase.SdkConfiguration> later = AppLovinMaxRuntime.InitializeAsync();
            AppLovinMaxRuntime.HandleSdkInitialized(configuration);

            Assert.That(await later, Is.SameAs(configuration));
            Assert.That(_starts, Is.EqualTo(1));
        }

        [Test]
        public async Task SuccessAfterAFailedResult_RaisesRecoveredOnce()
        {
            int recovered = 0;
            AppLovinMaxRuntime.InitializationRecovered += () => recovered++;
            Task<MaxSdkBase.SdkConfiguration> start = AppLovinMaxRuntime.InitializeAsync();
            AppLovinMaxRuntime.HandleSdkInitialized(Configuration(false));
            AppLovinMaxRuntime.HandleSdkInitialized(Configuration(false));

            Assert.That((await start).IsSuccessfullyInitialized, Is.False);
            Assert.That(recovered, Is.Zero);

            AppLovinMaxRuntime.HandleSdkInitialized(Configuration(true));
            Assert.That(recovered, Is.EqualTo(1));
            Assert.That(_starts, Is.EqualTo(1));
        }

        [Test]
        public async Task SuccessOnTheFirstResult_DoesNotRaiseRecovered()
        {
            int recovered = 0;
            AppLovinMaxRuntime.InitializationRecovered += () => recovered++;
            Task<MaxSdkBase.SdkConfiguration> start = AppLovinMaxRuntime.InitializeAsync();
            AppLovinMaxRuntime.HandleSdkInitialized(Configuration(true));

            Assert.That((await start).IsSuccessfullyInitialized, Is.True);
            Assert.That(recovered, Is.Zero);
        }

        private static MaxSdkBase.SdkConfiguration Configuration(bool succeeded) =>
            MaxSdkBase.SdkConfiguration.Create(new Dictionary<string, object>
            {
                ["isSuccessfullyInitialized"] = succeeded ? "true" : "false",
            });

        private static async Task<Exception> CaptureAsync<T>(Task<T> task)
        {
            try
            {
                await task;
                return null;
            }
            catch (Exception exception)
            {
                return exception;
            }
        }
    }
}
