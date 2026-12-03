using System;
using System.Threading.Tasks;
using NUnit.Framework;

namespace UnityArchitect.Platforms.Unity.AppLovinMAX.Tests
{
    public sealed class AppLovinMaxCmpCoordinatorTests
    {
        private int _shows;
        private Action<MaxCmpError> _callback;

        [SetUp]
        public void SetUp()
        {
            _shows = 0;
            _callback = null;
            AppLovinMaxCmpCoordinator.ShowCmp = callback =>
            {
                _shows++;
                _callback = callback;
            };
        }

        [TearDown]
        public void TearDown()
        {
            AppLovinMaxCmpCoordinator.CompleteActiveOperation(null);
        }

        [Test]
        public async Task ConcurrentCallers_ShareOneForm()
        {
            Task<MaxCmpError> first = AppLovinMaxCmpCoordinator.ShowForExistingUserAsync();
            Task<MaxCmpError> second = AppLovinMaxCmpCoordinator.ShowForExistingUserAsync();
            _callback(null);

            Assert.That(await first, Is.Null);
            Assert.That(await second, Is.Null);
            Assert.That(_shows, Is.EqualTo(1));
        }

        [Test]
        public async Task AfterCompletion_NextCallShowsANewForm()
        {
            Task<MaxCmpError> first = AppLovinMaxCmpCoordinator.ShowForExistingUserAsync();
            _callback(null);
            await first;

            Task<MaxCmpError> second = AppLovinMaxCmpCoordinator.ShowForExistingUserAsync();
            _callback(null);
            await second;

            Assert.That(_shows, Is.EqualTo(2));
        }

        [Test]
        public async Task ShowFailure_ReachesCaller_AndNextCallRetries()
        {
            AppLovinMaxCmpCoordinator.ShowCmp = _ =>
            {
                _shows++;
                throw new InvalidOperationException("no cmp");
            };

            try
            {
                await AppLovinMaxCmpCoordinator.ShowForExistingUserAsync();
                Assert.Fail("Expected the show failure to reach the caller.");
            }
            catch (InvalidOperationException)
            {
            }

            AppLovinMaxCmpCoordinator.ShowCmp = callback =>
            {
                _shows++;
                callback(null);
            };
            await AppLovinMaxCmpCoordinator.ShowForExistingUserAsync();

            Assert.That(_shows, Is.EqualTo(2));
        }
    }
}
