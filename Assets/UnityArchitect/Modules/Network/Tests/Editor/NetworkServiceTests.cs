using System;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Systems.Network.Tests
{
    public sealed class NetworkServiceTests
    {
        [Test]
        public async Task RetryExecutor_WhenTransientFailureOccurs_Retries()
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(new NetworkModule());

            using (IApplication application = builder.Build())
            {
                IRetryExecutor retry = application.Services
                    .GetRequiredService<IRetryExecutor>();
                int attempts = 0;

                int value = await retry.ExecuteAsync(
                    _ =>
                    {
                        attempts++;
                        return attempts < 3
                            ? Task.FromException<int>(
                                new InvalidOperationException("transient"))
                            : Task.FromResult(42);
                    },
                    new RetryOptions(
                        3,
                        TimeSpan.Zero,
                        shouldRetry: (_, __) => true));

                Assert.That(value, Is.EqualTo(42));
                Assert.That(attempts, Is.EqualTo(3));
            }
        }

        [Test]
        public void RetryOptions_WhenClassifierMissing_FailsFast()
        {
            Assert.That(
                () => new RetryOptions(2, TimeSpan.Zero),
                Throws.TypeOf<ArgumentNullException>());
        }
    }
}
